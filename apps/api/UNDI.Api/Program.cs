using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UNDI.Api.Matching;
using UNDI.Api.Ocr;
using UNDI.Api.Persistence;
using UNDI.Api.Processing;
using UNDI.Api.Processing.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:5000");
builder.Services.AddOpenApi();

builder.Services.AddDbContext<ApplicationDbContext>(opts =>
    opts.UseNpgsql(
        builder.Configuration.GetConnectionString("Default")
        ?? builder.Configuration["DATABASE_URL"]
        ?? throw new InvalidOperationException("DATABASE_URL not configured")));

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

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
