using Ticket.Api.Models.Requests;
using Ticket.Api.Models.Responses;

namespace Ticket.Api.Services;

public interface IWorkItemService
{
    Task<WorkItemDetailsResponse?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkItemQuickUpdateResponse?> UpdateAsync(Guid id, WorkItemQuickUpdateRequest request, CancellationToken cancellationToken);
    Task<ProcessingUpdateResponse?> AddProcessingUpdateAsync(Guid id, ProcessingUpdateRequest request, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> PauseAsync(Guid id, PauseWorkItemRequest request, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> ResumeAsync(Guid id, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> CloseAsync(Guid id, CloseWorkItemRequest request, CancellationToken cancellationToken);
    Task<AttachmentPresignResponse> PresignAttachmentAsync(Guid id, AttachmentPresignRequest request, CancellationToken cancellationToken);
    Task<AttachmentFinalizeResponse?> FinalizeAttachmentAsync(Guid id, AttachmentFinalizeRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CommentResponse>> GetCommentsAsync(Guid id, DateTimeOffset? after, int limit, CancellationToken cancellationToken);
    Task<CommentResponse?> AddCommentAsync(Guid id, CommentCreateRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> AddTagsAsync(Guid id, TagsUpsertRequest request, CancellationToken cancellationToken);
    Task<bool> RemoveTagAsync(Guid id, string tag, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> SuggestTagsAsync(string query, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AuditLogEntryResponse>> GetAuditLogAsync(Guid id, CancellationToken cancellationToken);
}
