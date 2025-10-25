using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class AttachmentFinalizeRequest
{
    [Required]
    [StringLength(512)]
    public string FileName { get; init; } = string.Empty;

    [StringLength(255)]
    public string? ContentType { get; init; }

    [Range(0, long.MaxValue)]
    public long Size { get; init; }

    [Required]
    [StringLength(1024)]
    public string StorageKey { get; init; } = string.Empty;

    [StringLength(2048)]
    public string? Note { get; init; }
}
