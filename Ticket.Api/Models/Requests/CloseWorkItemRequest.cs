using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Ticket.Api.Models.Requests;

public sealed class CloseWorkItemRequest
{
    [Required]
    [StringLength(64)]
    public string ResolutionCode { get; init; } = string.Empty;

    [Required]
    [StringLength(4000)]
    public string ResolutionNote { get; init; } = string.Empty;

    public IDictionary<string, object>? Survey { get; init; }

    public IReadOnlyCollection<ProcessingAttachmentRequest> Attachments { get; init; } = Array.Empty<ProcessingAttachmentRequest>();
}
