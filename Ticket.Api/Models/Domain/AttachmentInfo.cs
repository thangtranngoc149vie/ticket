namespace Ticket.Api.Models.Domain;

public sealed record AttachmentInfo(Guid Id, string FileName, string? ContentType, long Size, string StorageKey, string Url);
