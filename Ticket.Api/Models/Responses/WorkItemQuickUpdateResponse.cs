namespace Ticket.Api.Models.Responses;

public sealed class WorkItemQuickUpdateResponse
{
    public bool Ok { get; init; }
    public IReadOnlyCollection<string> UpdatedFields { get; init; } = Array.Empty<string>();
    public DateTimeOffset UpdatedAt { get; init; }
}
