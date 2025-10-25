using Ticket.Api.Models.Requests;
using Ticket.Api.Models.Responses;
using Ticket.Api.Repositories;
using Ticket.Api.Security;

namespace Ticket.Api.Services;

public sealed class WorkItemService(IWorkItemRepository repository, IUserContext userContext) : IWorkItemService
{
    private readonly IWorkItemRepository _repository = repository;
    private readonly IUserContext _userContext = userContext;

    public async Task<WorkItemDetailsResponse?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var includeInternal = _userContext.Permissions.Contains(TicketPermissions.ViewInternalNote);
        var details = await _repository.GetWorkItemDetailsAsync(id, _userContext.OrgId, includeInternal, cancellationToken).ConfigureAwait(false);
        if (details is null)
        {
            return null;
        }

        details.Permissions = new WorkItemPermissionResponse
        {
            CanUpdate = _userContext.Permissions.Contains(TicketPermissions.Update),
            CanPause = _userContext.Permissions.Contains(TicketPermissions.Pause),
            CanClose = _userContext.Permissions.Contains(TicketPermissions.Close),
            CanComment = _userContext.Permissions.Contains(TicketPermissions.Comment)
        };

        return details;
    }

    public Task<WorkItemQuickUpdateResponse?> UpdateAsync(Guid id, WorkItemQuickUpdateRequest request, CancellationToken cancellationToken)
        => _repository.UpdateWorkItemAsync(id, request, cancellationToken);

    public async Task<ProcessingUpdateResponse?> AddProcessingUpdateAsync(Guid id, ProcessingUpdateRequest request, CancellationToken cancellationToken)
    {
        ValidateTags(request.TagsAdd);
        ValidateTags(request.TagsRemove);
        return await _repository.AddProcessingUpdateAsync(id, request, _userContext.UserId, cancellationToken).ConfigureAwait(false);
    }

    public Task<StatusTransitionResponse?> PauseAsync(Guid id, PauseWorkItemRequest request, CancellationToken cancellationToken)
        => _repository.PauseWorkItemAsync(id, request, _userContext.UserId, cancellationToken);

    public Task<StatusTransitionResponse?> ResumeAsync(Guid id, CancellationToken cancellationToken)
        => _repository.ResumeWorkItemAsync(id, _userContext.UserId, cancellationToken);

    public async Task<StatusTransitionResponse?> CloseAsync(Guid id, CloseWorkItemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ResolutionCode))
        {
            throw new ArgumentException("Resolution code is required.", nameof(request));
        }

        return await _repository.CloseWorkItemAsync(id, request, _userContext.UserId, cancellationToken).ConfigureAwait(false);
    }

    public Task<AttachmentPresignResponse> PresignAttachmentAsync(Guid id, AttachmentPresignRequest request, CancellationToken cancellationToken)
        => _repository.CreatePresignedAttachmentAsync(id, request, _userContext.UserId, cancellationToken);

    public Task<AttachmentFinalizeResponse?> FinalizeAttachmentAsync(Guid id, AttachmentFinalizeRequest request, CancellationToken cancellationToken)
        => _repository.FinalizeAttachmentAsync(id, request, _userContext.UserId, cancellationToken);

    public Task<IReadOnlyCollection<CommentResponse>> GetCommentsAsync(Guid id, DateTimeOffset? after, int limit, CancellationToken cancellationToken)
    {
        var includeInternal = _userContext.Permissions.Contains(TicketPermissions.ViewInternalNote);
        return _repository.GetCommentsAsync(id, after, limit, includeInternal, cancellationToken);
    }

    public async Task<CommentResponse?> AddCommentAsync(Guid id, CommentCreateRequest request, CancellationToken cancellationToken)
    {
        if (request.IsInternal && !_userContext.Permissions.Contains(TicketPermissions.ViewInternalNote))
        {
            throw new InvalidOperationException("User is not allowed to create internal comments.");
        }

        return await _repository.AddCommentAsync(id, request, _userContext.UserId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyCollection<string>> AddTagsAsync(Guid id, TagsUpsertRequest request, CancellationToken cancellationToken)
    {
        ValidateTags(request.Tags);
        return await _repository.AddTagsAsync(id, request.Tags, cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> RemoveTagAsync(Guid id, string tag, CancellationToken cancellationToken)
    {
        ValidateTag(tag);
        return _repository.RemoveTagAsync(id, tag, cancellationToken);
    }

    public Task<IReadOnlyCollection<string>> SuggestTagsAsync(string query, CancellationToken cancellationToken)
        => _repository.SuggestTagsAsync(query, cancellationToken);

    public Task<IReadOnlyCollection<AuditLogEntryResponse>> GetAuditLogAsync(Guid id, CancellationToken cancellationToken)
        => _repository.GetAuditLogAsync(id, cancellationToken);

    private void ValidateTags(IEnumerable<string> tags)
    {
        foreach (var tag in tags)
        {
            ValidateTag(tag);
        }
    }

    private void ValidateTag(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            throw new ArgumentException("Tag cannot be empty.", nameof(tag));
        }

        if (tag.Length > 32)
        {
            throw new ArgumentException("Tag is too long (max 32 characters).", nameof(tag));
        }

        if (!tag.All(c => char.IsLetterOrDigit(c) || c is '-' or '_' ))
        {
            throw new ArgumentException("Tag contains invalid characters.", nameof(tag));
        }
    }
}
