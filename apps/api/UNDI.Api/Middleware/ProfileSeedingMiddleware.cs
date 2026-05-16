using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UNDI.Api.Persistence;

namespace UNDI.Api.Middleware;

/// <summary>
/// Ensures a row exists in <c>profiles</c> for every authenticated request's
/// JWT subject, seeding role='reviewer' / org_id=null on first contact.
///
/// Anonymous traffic (e.g. <c>/health</c>) is skipped — the middleware
/// inspects <see cref="HttpContext.User"/> and bails when the principal
/// is unauthenticated, so anonymous routes pay no database cost.
///
/// Idempotency: the insert is dispatched as
/// <c>INSERT ... ON CONFLICT (id) DO NOTHING</c>. The first request wins;
/// subsequent requests with the same <c>sub</c> are server-side no-ops.
/// This is concurrency-safe — two parallel first requests will race,
/// PostgreSQL handles the conflict, and no PK-violation surfaces to the
/// application.
///
/// Placement: must run AFTER <c>UseAuthentication</c>/<c>UseAuthorization</c>
/// (so <see cref="HttpContext.User"/> is populated) and BEFORE endpoint
/// invocation.
/// </summary>
public sealed class ProfileSeedingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ProfileSeedingMiddleware> _logger;

    public ProfileSeedingMiddleware(
        RequestDelegate next,
        ILogger<ProfileSeedingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ApplicationDbContext db)
    {
        // Anonymous traffic — skip entirely. /health and any other unauth
        // endpoints must not pay the round-trip cost.
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        // Supabase JWTs carry the user id in the `sub` claim. The
        // Microsoft JwtBearer handler maps it to ClaimTypes.NameIdentifier
        // by default, so fall back to that when the raw claim is absent.
        var rawSub = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(rawSub, out var sub))
        {
            // Authenticated principal without a parseable sub is unexpected
            // but must not 500 the request — let the endpoint decide.
            await _next(context);
            return;
        }

        try
        {
            // ON CONFLICT DO NOTHING is the only insert path. Two parallel
            // first requests will both attempt the INSERT; PostgreSQL
            // resolves the race deterministically without raising a
            // PK-violation to EF Core.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO profiles (id, role, org_id) VALUES ({sub}, 'reviewer', NULL) ON CONFLICT (id) DO NOTHING",
                context.RequestAborted);
        }
        catch (Exception ex)
        {
            // Do not swallow — observability + correct 500 surfacing is more
            // important than a "soft" continue. Log structured context so the
            // failure is debuggable from logs alone.
            _logger.LogError(
                ex,
                "Failed to seed profile row for sub {Sub}",
                sub);
            throw;
        }

        await _next(context);
    }
}
