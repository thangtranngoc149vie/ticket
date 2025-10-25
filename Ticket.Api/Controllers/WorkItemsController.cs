using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Ticket.Api.Models.Requests;
using Ticket.Api.Models.Responses;
using Ticket.Api.Security;
using Ticket.Api.Services;

namespace Ticket.Api.Controllers;

[ApiController]
[Route("api/crm/work-items")]
public class WorkItemsController(IWorkItemService service, IUserContext userContext) : ControllerBase
{
    private readonly IWorkItemService _service = service;
    private readonly IUserContext _userContext = userContext;

    [HttpGet("{id:guid}")]
    [Authorize(Policy = TicketPermissions.Read)]
    public async Task<ActionResult<WorkItemDetailsResponse>> GetWorkItemAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.GetDetailsAsync(id, cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            return NotFound();
        }

        return Ok(result);
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = TicketPermissions.Update)]
    public async Task<ActionResult<WorkItemQuickUpdateResponse>> UpdateWorkItemAsync(Guid id, [FromBody] WorkItemQuickUpdateRequest request, CancellationToken cancellationToken)
    {
        if (request.AssigneeId is null && request.DepartmentId is null && request.Status is null)
        {
            return BadRequest("At least one field must be provided.");
        }

        var result = await _service.UpdateAsync(id, request, cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            if (request.UpdatedAt.HasValue)
            {
                return Conflict("The work item has been modified by another process.");
            }

            return NotFound();
        }

        return Ok(result);
    }

    [HttpPost("{id:guid}/updates")]
    [Authorize(Policy = TicketPermissions.Comment)]
    public async Task<ActionResult<ProcessingUpdateResponse>> AddProcessingUpdateAsync(Guid id, [FromBody] ProcessingUpdateRequest request, CancellationToken cancellationToken)
    {
        if (request.Attachments.Count > 0 && !_userContext.Permissions.Contains(TicketPermissions.Attach))
        {
            return Forbid();
        }

        if ((request.TagsAdd.Count > 0 || request.TagsRemove.Count > 0) && !_userContext.Permissions.Contains(TicketPermissions.Tag))
        {
            return Forbid();
        }

        try
        {
            var result = await _service.AddProcessingUpdateAsync(id, request, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(GetWorkItemAsync), new { id }, result);
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/pause")]
    [Authorize(Policy = TicketPermissions.Pause)]
    public async Task<ActionResult<StatusTransitionResponse>> PauseAsync(Guid id, [FromBody] PauseWorkItemRequest request, CancellationToken cancellationToken)
    {
        if (!_userContext.Permissions.Contains(TicketPermissions.WorkflowControl))
        {
            return Forbid();
        }

        var result = await _service.PauseAsync(id, request, cancellationToken).ConfigureAwait(false);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:guid}/resume")]
    [Authorize(Policy = TicketPermissions.Resume)]
    public async Task<ActionResult<StatusTransitionResponse>> ResumeAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!_userContext.Permissions.Contains(TicketPermissions.WorkflowControl))
        {
            return Forbid();
        }

        var result = await _service.ResumeAsync(id, cancellationToken).ConfigureAwait(false);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Policy = TicketPermissions.Close)]
    public async Task<ActionResult<StatusTransitionResponse>> CloseAsync(Guid id, [FromBody] CloseWorkItemRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.CloseAsync(id, request, cancellationToken).ConfigureAwait(false);
            return result is null ? NotFound() : Ok(result);
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/attachments/presign")]
    [Authorize(Policy = TicketPermissions.Attach)]
    public async Task<ActionResult<AttachmentPresignResponse>> PresignAttachmentAsync(Guid id, [FromBody] AttachmentPresignRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.PresignAttachmentAsync(id, request, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }

    [HttpPost("{id:guid}/attachments")]
    [Authorize(Policy = TicketPermissions.Attach)]
    public async Task<ActionResult<AttachmentFinalizeResponse>> FinalizeAttachmentAsync(Guid id, [FromBody] AttachmentFinalizeRequest request, CancellationToken cancellationToken)
    {
        var result = await _service.FinalizeAttachmentAsync(id, request, cancellationToken).ConfigureAwait(false);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("{id:guid}/comments")]
    [Authorize(Policy = TicketPermissions.Read)]
    public async Task<ActionResult<IReadOnlyCollection<CommentResponse>>> GetCommentsAsync(Guid id, [FromQuery] DateTimeOffset? after, [FromQuery] int limit = 50, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);
        var result = await _service.GetCommentsAsync(id, after, limit, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }

    [HttpPost("{id:guid}/comments")]
    [Authorize(Policy = TicketPermissions.Comment)]
    public async Task<ActionResult<CommentResponse>> AddCommentAsync(Guid id, [FromBody] CommentCreateRequest request, CancellationToken cancellationToken)
    {
        if (request.IsInternal && !_userContext.Permissions.Contains(TicketPermissions.ViewInternalNote))
        {
            return Forbid();
        }

        var result = await _service.AddCommentAsync(id, request, cancellationToken).ConfigureAwait(false);
        return result is null ? NotFound() : CreatedAtAction(nameof(GetCommentsAsync), new { id }, result);
    }

    [HttpPost("{id:guid}/tags")]
    [Authorize(Policy = TicketPermissions.Tag)]
    public async Task<ActionResult<IReadOnlyCollection<string>>> AddTagsAsync(Guid id, [FromBody] TagsUpsertRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _service.AddTagsAsync(id, request, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
    }

    [HttpDelete("{id:guid}/tags/{tag}")]
    [Authorize(Policy = TicketPermissions.Tag)]
    public async Task<IActionResult> RemoveTagAsync(Guid id, string tag, CancellationToken cancellationToken)
    {
        try
        {
            var removed = await _service.RemoveTagAsync(id, tag, cancellationToken).ConfigureAwait(false);
            return removed ? NoContent() : NotFound();
        }
        catch (ArgumentException ex)
        {
            return UnprocessableEntity(new { error = ex.Message });
        }
    }

    [HttpGet("tags")]
    [Authorize(Policy = TicketPermissions.Tag)]
    public async Task<ActionResult<IReadOnlyCollection<string>>> SuggestTagsAsync([FromQuery(Name = "suggest")] string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return BadRequest("Query is required.");
        }

        var result = await _service.SuggestTagsAsync(query, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }

    [HttpGet("{id:guid}/audit-log")]
    [Authorize(Policy = TicketPermissions.Read)]
    public async Task<ActionResult<IReadOnlyCollection<AuditLogEntryResponse>>> GetAuditLogAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await _service.GetAuditLogAsync(id, cancellationToken).ConfigureAwait(false);
        return Ok(result);
    }
}
