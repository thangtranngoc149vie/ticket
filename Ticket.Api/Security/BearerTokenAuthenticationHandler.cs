using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ticket.Api.Security;

public sealed class BearerTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var values))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var header = values.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var token = header["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return Task.FromResult(AuthenticateResult.Fail("Missing bearer token."));
        }

        try
        {
            var principal = BuildPrincipal(token);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Unable to parse bearer token");
            return Task.FromResult(AuthenticateResult.Fail("Invalid bearer token."));
        }
    }

    private static ClaimsPrincipal BuildPrincipal(string token)
    {
        // Token format (debug/dev only): key=value pairs separated by ';'
        // user_id=<guid>;org_id=<guid>;name=<string>;perms=crm:ticket:read,crm:ticket:update;roles=Agent,Tech
        var claims = new List<Claim>();
        var segments = token.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var segment in segments)
        {
            var kvp = segment.Split('=', 2);
            if (kvp.Length != 2)
            {
                continue;
            }

            var key = kvp[0].Trim().ToLowerInvariant();
            var value = kvp[1].Trim();

            switch (key)
            {
                case "user_id":
                case "userid":
                    claims.Add(new Claim(ClaimTypes.NameIdentifier, value));
                    break;
                case "org_id":
                case "orgid":
                    claims.Add(new Claim(TicketClaimTypes.OrgId, value));
                    break;
                case "name":
                    claims.Add(new Claim(ClaimTypes.Name, value));
                    break;
                case "perms":
                case "permissions":
                    foreach (var permission in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        claims.Add(new Claim(TicketClaimTypes.Permission, permission));
                    }
                    break;
                case "roles":
                    foreach (var role in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        claims.Add(new Claim(ClaimTypes.Role, role));
                    }
                    break;
                default:
                    claims.Add(new Claim(key, value));
                    break;
            }
        }

        if (claims.All(c => c.Type != ClaimTypes.NameIdentifier))
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, Guid.Empty.ToString()));
        }

        var identity = new ClaimsIdentity(claims, "Bearer");
        return new ClaimsPrincipal(identity);
    }
}
