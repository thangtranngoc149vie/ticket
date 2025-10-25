namespace Ticket.Api.Models.Responses;

public sealed class AttachmentFinalizeResponse
{
    public Guid Id { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string? ContentType { get; init; }
    public long Size { get; init; }
    public string StorageKey { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
}
