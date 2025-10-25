using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class WorkItemQuickUpdateRequest
{
    public Guid? AssigneeId { get; init; }
    public Guid? DepartmentId { get; init; }

    [RegularExpression("^(open|in_progress|pending)$", ErrorMessage = "Status must be open, in_progress or pending.")]
    public string? Status { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }
}
