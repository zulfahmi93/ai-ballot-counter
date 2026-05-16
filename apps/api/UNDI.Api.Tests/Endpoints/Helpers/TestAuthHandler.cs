using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace UNDI.Api.Tests.Endpoints.Helpers;

/// <summary>
/// Test authentication handler that authenticates with a fixed test user
/// unless the request carries an <c>X-Test-Sub</c> header, in which case
/// that value is used as the JWT <c>sub</c> claim. This lets individual
/// tests inject a per-request subject without rebuilding the auth scheme.
/// </summary>
public sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string UserId = "550e8400-e29b-41d4-a716-446655440000";
    public new const string Scheme = "TestScheme";
    public const string SubHeader = "X-Test-Sub";

    public TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Allow tests to override the JWT subject for this single request.
        var sub = Request.Headers.TryGetValue(SubHeader, out var values)
                  && !string.IsNullOrWhiteSpace(values.ToString())
            ? values.ToString()
            : UserId;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, sub),
            new("sub", sub),
            new("role", "authenticated"),
        };

        var identity = new ClaimsIdentity(claims, Scheme);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
