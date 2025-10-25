using Ticket.Api.Models.Requests;
using Ticket.Api.Models.Responses;

namespace Ticket.Api.Repositories;

public interface IWorkItemRepository
{
    Task<WorkItemDetailsResponse?> GetWorkItemDetailsAsync(Guid id, Guid? orgId, bool includeInternalNotes, CancellationToken cancellationToken);
    Task<WorkItemQuickUpdateResponse?> UpdateWorkItemAsync(Guid id, WorkItemQuickUpdateRequest request, CancellationToken cancellationToken);
    Task<ProcessingUpdateResponse?> AddProcessingUpdateAsync(Guid id, ProcessingUpdateRequest request, Guid userId, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> PauseWorkItemAsync(Guid id, PauseWorkItemRequest request, Guid userId, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> ResumeWorkItemAsync(Guid id, Guid userId, CancellationToken cancellationToken);
    Task<StatusTransitionResponse?> CloseWorkItemAsync(Guid id, CloseWorkItemRequest request, Guid userId, CancellationToken cancellationToken);
    Task<AttachmentPresignResponse> CreatePresignedAttachmentAsync(Guid id, AttachmentPresignRequest request, Guid userId, CancellationToken cancellationToken);
    Task<AttachmentFinalizeResponse?> FinalizeAttachmentAsync(Guid id, AttachmentFinalizeRequest request, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CommentResponse>> GetCommentsAsync(Guid id, DateTimeOffset? after, int limit, bool includeInternal, CancellationToken cancellationToken);
    Task<CommentResponse?> AddCommentAsync(Guid id, CommentCreateRequest request, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> AddTagsAsync(Guid id, IEnumerable<string> tags, CancellationToken cancellationToken);
    Task<bool> RemoveTagAsync(Guid id, string tag, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<string>> SuggestTagsAsync(string query, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AuditLogEntryResponse>> GetAuditLogAsync(Guid id, CancellationToken cancellationToken);
}
