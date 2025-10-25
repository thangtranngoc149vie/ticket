namespace Ticket.Api.Models.Common;

public sealed record UserSummary(Guid Id, string FullName, string? Email, string? Avatar);
