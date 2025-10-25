namespace Ticket.Api.Models.Responses;

public sealed class AttachmentPresignResponse
{
    public string S3Key { get; init; } = string.Empty;
    public string UploadUrl { get; init; } = string.Empty;
    public int ExpiresInSeconds { get; init; }
}
