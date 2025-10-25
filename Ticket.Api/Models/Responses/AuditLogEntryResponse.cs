namespace Ticket.Api.Models.Responses;

public sealed class AuditLogEntryResponse
{
    public Guid Id { get; init; }
    public string Entity { get; init; } = string.Empty;
    public Guid EntityId { get; init; }
    public string Action { get; init; } = string.Empty;
    public object? Data { get; init; }
    public Guid CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
