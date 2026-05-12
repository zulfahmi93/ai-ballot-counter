using Microsoft.EntityFrameworkCore;
using UNDI.Api.Matching;
using UNDI.Api.Persistence;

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

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
