using Ticket.Api.Models.Common;
using Ticket.Api.Models.Domain;

namespace Ticket.Api.Models.Responses;

public sealed class WorkItemDetailsResponse
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public LookupItem? Category { get; set; }
    public LookupItem? Subcategory { get; set; }
    public UserSummary? Requester { get; set; }
    public UserSummary? Assignee { get; set; }
    public LookupItem? Department { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public SlaInfo? Sla { get; set; }
    public IReadOnlyCollection<string> Tags { get; set; } = Array.Empty<string>();
    public IReadOnlyCollection<AttachmentSummary> Attachments { get; set; } = Array.Empty<AttachmentSummary>();
    public WorkItemPermissionResponse Permissions { get; set; } = new();
    public IReadOnlyDictionary<string, string> Shortcuts { get; set; } = new Dictionary<string, string>();
}

public sealed record SlaInfo(string Status, long RemainingSeconds);

public sealed record AttachmentSummary(Guid Id, string FileName, long Size, string? Url);

public sealed class WorkItemPermissionResponse
{
    public bool CanUpdate { get; set; }
    public bool CanPause { get; set; }
    public bool CanClose { get; set; }
    public bool CanComment { get; set; }
}
