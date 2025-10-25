using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class ProcessingUpdateRequest
{
    [Required]
    [StringLength(4000)]
    public string Body { get; init; } = string.Empty;

    [Range(0, int.MaxValue, ErrorMessage = "Time spent must be zero or positive.")]
    public int TimeSpentMinutes { get; init; }

    public bool IsInternal { get; init; }

    public IReadOnlyCollection<ProcessingAttachmentRequest> Attachments { get; init; } = Array.Empty<ProcessingAttachmentRequest>();

    public IReadOnlyCollection<string> TagsAdd { get; init; } = Array.Empty<string>();

    public IReadOnlyCollection<string> TagsRemove { get; init; } = Array.Empty<string>();

    [RegularExpression("^(open|in_progress|pending|resolved|closed)$", ErrorMessage = "Invalid status value.")]
    public string? NextStatus { get; init; }
}

public sealed class ProcessingAttachmentRequest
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
    public string? PublicUrl { get; init; }
}
