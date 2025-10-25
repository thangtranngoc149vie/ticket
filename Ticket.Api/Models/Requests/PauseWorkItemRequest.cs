using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class PauseWorkItemRequest
{
    [Required]
    [StringLength(2000)]
    public string Reason { get; init; } = string.Empty;

    public DateTimeOffset? ExpectedResumeAt { get; init; }
}
