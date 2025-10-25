using System.Security.Claims;

namespace Ticket.Api.Security;

public sealed class UserContext(IHttpContextAccessor httpContextAccessor) : IUserContext
{
    public ClaimsPrincipal Principal => httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();

    public Guid UserId
    {
        get
        {
            var value = Principal.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out var id) ? id : Guid.Empty;
        }
    }

    public Guid? OrgId
    {
        get
        {
            var value = Principal.FindFirstValue(TicketClaimTypes.OrgId);
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public IReadOnlyCollection<string> Permissions
        => Principal.FindAll(TicketClaimTypes.Permission).Select(c => c.Value).ToArray();
}
