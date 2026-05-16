using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UNDI.Api.Endpoints;
using UNDI.Api.Matching;
using UNDI.Api.Middleware;
using UNDI.Api.Ocr;
using UNDI.Api.Persistence;
using UNDI.Api.Processing;
using UNDI.Api.Processing.Telemetry;
using UNDI.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Mirror the 20MB client-side gate (apps/web/src/hooks/use-ballot-upload.ts).
// Bodies larger than this are rejected with 413 before the multipart binder reads them.
const long MaxRequestBodyBytes = 20L * 1024 * 1024;

builder.WebHost.UseUrls("http://0.0.0.0:5000");
builder.WebHost.ConfigureKestrel(opts =>
{
    opts.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
});
builder.Services.Configure<FormOptions>(opts =>
{
    opts.MultipartBodyLengthLimit = MaxRequestBodyBytes;
});
builder.Services.AddOpenApi();

// System-wide snake_case JSON (architect §2)
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(o =>
{
    o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

builder.Services.AddProblemDetails();

// Connection string is validated lazily inside the lambda (not at Build()).
// The test fixture removes this registration via ConfigureWebHost before any DbContext
// is resolved, so the lambda — and therefore the throw — never runs in tests.
builder.Services.AddDbContext<ApplicationDbContext>(opts =>
{
    var cs = builder.Configuration.GetConnectionString("Default")
        ?? builder.Configuration["DATABASE_URL"];
    if (string.IsNullOrWhiteSpace(cs))
    {
        throw new InvalidOperationException(
            "DATABASE_URL (or ConnectionStrings:Default) is required. " +
            "Set the environment variable or add a ConnectionStrings section to appsettings.");
    }
    opts.UseNpgsql(cs);
});

builder.Services.Configure<MatchingOptions>(
    builder.Configuration.GetSection(MatchingOptions.SectionName));
builder.Services.AddSingleton<IMatcher, Matcher>();

// Cycle 3.9 — metrics infrastructure
builder.Services.AddMetrics();

// Cycle 3.9 — OCR client
builder.Services.Configure<OcrOptions>(builder.Configuration.GetSection(OcrOptions.SectionName));
builder.Services.AddHttpClient<IOcrClient, OcrClient>((sp, c) =>
{
    var opts = sp.GetRequiredService<IOptions<OcrOptions>>().Value;
    c.BaseAddress = new Uri(opts.BaseUrl);
    c.Timeout = opts.Timeout;
}).AddOcrResilienceHandler();

// Supabase Storage named client (architect §11)
builder.Services.AddHttpClient("SupabaseStorage");

// Cycle 3.9 — Job queue + processor
builder.Services.AddSingleton(Channel.CreateBounded<BallotJob>(new BoundedChannelOptions(256)
{
    FullMode = BoundedChannelFullMode.Wait,
    SingleReader = true,
    SingleWriter = false,
}));
builder.Services.AddSingleton(sp => sp.GetRequiredService<Channel<BallotJob>>().Reader);
builder.Services.AddSingleton(sp => sp.GetRequiredService<Channel<BallotJob>>().Writer);

builder.Services.AddSingleton<BallotProcessingMetrics>();
builder.Services.AddScoped<IBallotProcessingService, BallotProcessingService>();
builder.Services.AddHostedService<BallotProcessor>();

// Cycle 3.10 — application services (architect §9)
builder.Services.AddScoped<IBallotService, BallotService>();
builder.Services.AddScoped<ITallyService, TallyService>();

// JwtBearer auth — default scheme for production (architect §5)
var supabaseUrl = builder.Configuration["SUPABASE_URL"] ?? builder.Configuration["Supabase:Url"] ?? string.Empty;

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opts =>
    {
        if (!string.IsNullOrEmpty(supabaseUrl))
        {
            opts.Authority = $"{supabaseUrl}/auth/v1";
            opts.Audience = "authenticated";
            opts.MetadataAddress = $"{supabaseUrl}/auth/v1/.well-known/openid-configuration";
            opts.RequireHttpsMetadata = false;
        }
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Enforce body-size cap before any heavier middleware runs.
// Kestrel ConfigureKestrel handles this in production, but TestServer (used by
// WebApplicationFactory in integration tests) does not honour Kestrel limits —
// so we short-circuit on Content-Length and also set the per-request feature
// for non-Content-Length transports (chunked encoding).
app.Use(async (context, next) =>
{
    if (context.Request.ContentLength is long len && len > MaxRequestBodyBytes)
    {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        return;
    }
    var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
    if (feature is { IsReadOnly: false })
    {
        feature.MaxRequestBodySize = MaxRequestBodyBytes;
    }
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

// Seed a profiles row on first authenticated request per JWT sub.
// Must run after UseAuthorization (so HttpContext.User is populated) and
// before endpoint invocation. Anonymous routes (/health, etc.) are skipped
// inside the middleware so they pay no DB cost.
app.UseMiddleware<ProfileSeedingMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Register all endpoint groups (architect §1)
app.MapElectionEndpoints();
app.MapBallotEndpoints();
app.MapCellEndpoints();
app.MapReviewEndpoints();
app.MapTallyEndpoints();

await app.RunAsync();

public partial class Program { }
