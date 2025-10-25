using System.Security.Claims;

namespace Ticket.Api.Security;

public interface IUserContext
{
    Guid UserId { get; }
    Guid? OrgId { get; }
    IReadOnlyCollection<string> Permissions { get; }
    ClaimsPrincipal Principal { get; }
}
