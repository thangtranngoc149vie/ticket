using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Logging;
using Ticket.Api.Infrastructure.Database;
using Ticket.Api.Models.Common;
using Ticket.Api.Models.Requests;
using Ticket.Api.Models.Responses;

namespace Ticket.Api.Repositories;

public sealed class WorkItemRepository(IDbConnectionFactory connectionFactory, ILogger<WorkItemRepository> logger) : IWorkItemRepository
{
    private readonly IDbConnectionFactory _connectionFactory = connectionFactory;
    private readonly ILogger<WorkItemRepository> _logger = logger;

    public async Task<WorkItemDetailsResponse?> GetWorkItemDetailsAsync(Guid id, Guid? orgId, bool includeInternalNotes, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        _ = includeInternalNotes; // Currently all returned fields are public; comments are filtered per request level.

        const string workItemSql = @"SELECT wi.id, wi.org_id AS OrgId, wi.type, wi.code, wi.title, wi.description, wi.priority,
            wi.status, wi.channel, wi.category_id, wi.subcategory_id, wi.requester_id, wi.assignee_id, wi.department_id,
            wi.due_at, wi.sla_status, wi.sla_policy_id, wi.time_spent_total,
            EXTRACT(EPOCH FROM (wi.due_at - NOW()))::bigint AS sla_remaining_seconds,
            wi.updated_at
        FROM work_items wi
        WHERE wi.id = @Id AND wi.type = 'ticket' AND wi.is_deleted = false";

        var workItem = await connection.QuerySingleOrDefaultAsync<WorkItemRow>(workItemSql, new { Id = id }).ConfigureAwait(false);
        if (workItem is null)
        {
            return null;
        }

        if (orgId.HasValue && workItem.OrgId != orgId)
        {
            _logger.LogWarning("Work item {WorkItemId} requested from another org. Requested org {OrgId}, entity org {EntityOrgId}", id, orgId, workItem.OrgId);
            return null;
        }

        var userIds = new List<Guid>();
        if (workItem.RequesterId.HasValue)
        {
            userIds.Add(workItem.RequesterId.Value);
        }
        if (workItem.AssigneeId.HasValue)
        {
            userIds.Add(workItem.AssigneeId.Value);
        }

        var userLookup = new Dictionary<Guid, UserSummary>();
        if (userIds.Count > 0)
        {
            const string usersSql = "SELECT u.id, u.full_name AS FullName, u.email, u.avatar_url AS Avatar FROM users u WHERE u.id = ANY(@Ids)";
            var users = await connection.QueryAsync<UserSummaryRow>(usersSql, new { Ids = userIds.ToArray() }).ConfigureAwait(false);
            foreach (var user in users)
            {
                userLookup[user.Id] = new UserSummary(user.Id, user.FullName, user.Email, user.Avatar);
            }
        }

        LookupItem? department = null;
        if (workItem.DepartmentId.HasValue)
        {
            const string departmentSql = "SELECT id, name FROM departments WHERE id = @Id";
            var row = await connection.QuerySingleOrDefaultAsync<LookupItemRow>(departmentSql, new { Id = workItem.DepartmentId.Value }).ConfigureAwait(false);
            if (row != null)
            {
                department = new LookupItem(row.Id, row.Name);
            }
        }

        LookupItem? category = null;
        if (workItem.CategoryId.HasValue)
        {
            const string categorySql = "SELECT id, name FROM categories WHERE id = @Id";
            var row = await connection.QuerySingleOrDefaultAsync<LookupItemRow>(categorySql, new { Id = workItem.CategoryId.Value }).ConfigureAwait(false);
            if (row != null)
            {
                category = new LookupItem(row.Id, row.Name);
            }
        }

        LookupItem? subcategory = null;
        if (workItem.SubcategoryId.HasValue)
        {
            const string subcategorySql = "SELECT id, name FROM categories WHERE id = @Id";
            var row = await connection.QuerySingleOrDefaultAsync<LookupItemRow>(subcategorySql, new { Id = workItem.SubcategoryId.Value }).ConfigureAwait(false);
            if (row != null)
            {
                subcategory = new LookupItem(row.Id, row.Name);
            }
        }

        const string tagsSql = "SELECT tag FROM work_item_tags WHERE work_item_id = @Id ORDER BY tag";
        var tags = (await connection.QueryAsync<string>(tagsSql, new { Id = id }).ConfigureAwait(false)).ToArray();

        const string attachmentsSql = @"SELECT id, file_name, size, storage_key, url
            FROM work_item_attachments WHERE work_item_id = @Id
            ORDER BY created_at DESC LIMIT 10";
        var attachments = (await connection.QueryAsync<AttachmentRow>(attachmentsSql, new { Id = id }).ConfigureAwait(false))
            .Select(row => new AttachmentSummary(row.Id, row.FileName, row.Size, row.Url))
            .ToArray();

        var response = new WorkItemDetailsResponse
        {
            Id = workItem.Id,
            Type = workItem.Type,
            Code = workItem.Code,
            Title = workItem.Title,
            Description = workItem.Description,
            Priority = workItem.Priority,
            Status = workItem.Status,
            Channel = workItem.Channel,
            Category = category,
            Subcategory = subcategory,
            Requester = workItem.RequesterId.HasValue && userLookup.TryGetValue(workItem.RequesterId.Value, out var requester) ? requester : null,
            Assignee = workItem.AssigneeId.HasValue && userLookup.TryGetValue(workItem.AssigneeId.Value, out var assignee) ? assignee : null,
            Department = department,
            DueAt = workItem.DueAt,
            Sla = workItem.DueAt.HasValue && workItem.SlaRemainingSeconds.HasValue
                ? new SlaInfo(workItem.SlaStatus ?? CalculateSlaStatus(workItem.DueAt.Value), workItem.SlaRemainingSeconds.Value)
                : null,
            Tags = tags,
            Attachments = attachments,
            Permissions = new WorkItemPermissionResponse
            {
                CanUpdate = true,
                CanPause = true,
                CanClose = true,
                CanComment = true
            },
            Shortcuts = new Dictionary<string, string>
            {
                ["submit"] = "Ctrl+Enter",
                ["switch_tab"] = "Alt+1..4"
            }
        };

        return response;
    }

    public async Task<WorkItemQuickUpdateResponse?> UpdateWorkItemAsync(Guid id, WorkItemQuickUpdateRequest request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (request.AssigneeId is null && request.DepartmentId is null && request.Status is null)
        {
            return null;
        }

        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        var updatedFields = new List<string>();

        var sqlParts = new List<string>();
        if (request.AssigneeId.HasValue)
        {
            sqlParts.Add("assignee_id = @AssigneeId");
            updatedFields.Add("assignee_id");
        }
        if (request.DepartmentId.HasValue)
        {
            sqlParts.Add("department_id = @DepartmentId");
            updatedFields.Add("department_id");
        }
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            sqlParts.Add("status = @Status");
            updatedFields.Add("status");
        }

        sqlParts.Add("updated_at = NOW()");

        var sql = $"UPDATE work_items SET {string.Join(", ", sqlParts)} WHERE id = @Id AND is_deleted = false";
        if (request.UpdatedAt.HasValue)
        {
            sql += " AND updated_at = @UpdatedAt";
        }

        sql += " RETURNING updated_at";

        var updatedAt = await connection.ExecuteScalarAsync<DateTimeOffset?>(new CommandDefinition(sql, new
        {
            Id = id,
            request.AssigneeId,
            request.DepartmentId,
            request.Status,
            UpdatedAt = request.UpdatedAt?.UtcDateTime
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (updatedAt is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new WorkItemQuickUpdateResponse
        {
            Ok = true,
            UpdatedFields = updatedFields,
            UpdatedAt = updatedAt.Value
        };
    }

    public async Task<ProcessingUpdateResponse?> AddProcessingUpdateAsync(Guid id, ProcessingUpdateRequest request, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string insertCommentSql = @"INSERT INTO work_item_comments (work_item_id, author_id, body, is_internal, time_spent_minutes, created_at)
            VALUES (@WorkItemId, @AuthorId, @Body, @IsInternal, @TimeSpent, NOW())
            RETURNING id, created_at";

        var comment = await connection.QuerySingleAsync<CommentRow>(new CommandDefinition(insertCommentSql, new
        {
            WorkItemId = id,
            AuthorId = userId,
            Body = request.Body,
            IsInternal = request.IsInternal,
            TimeSpent = request.TimeSpentMinutes > 0 ? request.TimeSpentMinutes : (int?)null
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        const string updateWorkItemSql = @"UPDATE work_items SET time_spent_total = COALESCE(time_spent_total, 0) + @Minutes,
                status = COALESCE(@NextStatus, status), updated_at = NOW()
            WHERE id = @Id
            RETURNING time_spent_total";

        var timeSpentTotal = await connection.ExecuteScalarAsync<int?>(new CommandDefinition(updateWorkItemSql, new
        {
            Id = id,
            Minutes = request.TimeSpentMinutes,
            NextStatus = request.NextStatus
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        var attachmentsAdded = 0;
        if (request.Attachments.Count > 0)
        {
            const string insertAttachmentSql = @"INSERT INTO work_item_attachments (id, work_item_id, file_name, content_type, size, storage_key, url, created_by, created_at)
                VALUES (@Id, @WorkItemId, @FileName, @ContentType, @Size, @StorageKey, COALESCE(@PublicUrl, ''), @CreatedBy, NOW())";

            foreach (var attachment in request.Attachments)
            {
                var attachmentId = Guid.NewGuid();
                await connection.ExecuteAsync(new CommandDefinition(insertAttachmentSql, new
                {
                    Id = attachmentId,
                    WorkItemId = id,
                    attachment.FileName,
                    attachment.ContentType,
                    attachment.Size,
                    StorageKey = attachment.StorageKey,
                    attachment.PublicUrl,
                    CreatedBy = userId
                }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
                attachmentsAdded++;
            }
        }

        if (request.TagsAdd.Count > 0)
        {
            const string insertTagSql = @"INSERT INTO work_item_tags (work_item_id, tag)
                VALUES (@WorkItemId, @Tag)
                ON CONFLICT DO NOTHING";
            foreach (var tag in request.TagsAdd)
            {
                await connection.ExecuteAsync(new CommandDefinition(insertTagSql, new { WorkItemId = id, Tag = tag }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
            }
        }

        if (request.TagsRemove.Count > 0)
        {
            const string deleteTagSql = "DELETE FROM work_item_tags WHERE work_item_id = @WorkItemId AND tag = @Tag";
            foreach (var tag in request.TagsRemove)
            {
                await connection.ExecuteAsync(new CommandDefinition(deleteTagSql, new { WorkItemId = id, Tag = tag }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
            }
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new ProcessingUpdateResponse
        {
            CommentId = comment.Id,
            AddedAttachments = attachmentsAdded,
            TimeSpentTotal = timeSpentTotal ?? 0
        };
    }

    public async Task<StatusTransitionResponse?> PauseWorkItemAsync(Guid id, PauseWorkItemRequest request, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string updateWorkItemSql = "UPDATE work_items SET status = 'pending', updated_at = NOW() WHERE id = @Id RETURNING updated_at";
        var updatedAt = await connection.ExecuteScalarAsync<DateTimeOffset?>(new CommandDefinition(updateWorkItemSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (updatedAt is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        const string pauseWorkflowSql = "UPDATE workflow_instances SET status = 'paused' WHERE work_item_id = @Id AND status = 'ongoing'";
        await connection.ExecuteAsync(new CommandDefinition(pauseWorkflowSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        const string insertAuditSql = @"INSERT INTO audit_logs (id, entity, entity_id, action, data, created_by, created_at)
            VALUES (@Id, 'work_item', @EntityId, 'pause', @Data::jsonb, @CreatedBy, NOW())";
        var auditPayload = JsonSerializer.Serialize(new { request.Reason, request.ExpectedResumeAt });
        await connection.ExecuteAsync(new CommandDefinition(insertAuditSql, new
        {
            Id = Guid.NewGuid(),
            EntityId = id,
            Data = auditPayload,
            CreatedBy = userId
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new StatusTransitionResponse
        {
            Ok = true,
            Status = "pending",
            UpdatedAt = updatedAt.Value
        };
    }

    public async Task<StatusTransitionResponse?> ResumeWorkItemAsync(Guid id, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string updateWorkItemSql = "UPDATE work_items SET status = 'in_progress', updated_at = NOW() WHERE id = @Id RETURNING updated_at";
        var updatedAt = await connection.ExecuteScalarAsync<DateTimeOffset?>(new CommandDefinition(updateWorkItemSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (updatedAt is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        const string resumeWorkflowSql = "UPDATE workflow_instances SET status = 'ongoing' WHERE work_item_id = @Id AND status = 'paused'";
        await connection.ExecuteAsync(new CommandDefinition(resumeWorkflowSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        const string insertAuditSql = @"INSERT INTO audit_logs (id, entity, entity_id, action, created_by, created_at)
            VALUES (@Id, 'work_item', @EntityId, 'resume', @CreatedBy, NOW())";
        await connection.ExecuteAsync(new CommandDefinition(insertAuditSql, new
        {
            Id = Guid.NewGuid(),
            EntityId = id,
            CreatedBy = userId
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new StatusTransitionResponse
        {
            Ok = true,
            Status = "in_progress",
            UpdatedAt = updatedAt.Value
        };
    }

    public async Task<StatusTransitionResponse?> CloseWorkItemAsync(Guid id, CloseWorkItemRequest request, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string closeWorkItemSql = @"UPDATE work_items SET status = 'closed', closed_at = NOW(), updated_at = NOW()
            WHERE id = @Id AND status <> 'closed'
            RETURNING updated_at, closed_at";
        var closed = await connection.QuerySingleOrDefaultAsync<(DateTimeOffset UpdatedAt, DateTimeOffset ClosedAt)?>(new CommandDefinition(closeWorkItemSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (closed is null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        const string completeWorkflowSql = @"UPDATE workflow_instances SET status = 'completed', completed_at = NOW()
            WHERE work_item_id = @Id AND status IN ('ongoing','paused')";
        await connection.ExecuteAsync(new CommandDefinition(completeWorkflowSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        const string insertResolutionCommentSql = @"INSERT INTO work_item_comments (id, work_item_id, author_id, body, is_internal, created_at)
            VALUES (@Id, @WorkItemId, @AuthorId, @Body, true, NOW())";
        await connection.ExecuteAsync(new CommandDefinition(insertResolutionCommentSql, new
        {
            Id = Guid.NewGuid(),
            WorkItemId = id,
            AuthorId = userId,
            Body = $"[CLOSED] {request.ResolutionNote}"
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        const string insertAuditSql = @"INSERT INTO audit_logs (id, entity, entity_id, action, data, created_by, created_at)
            VALUES (@Id, 'work_item', @EntityId, 'close', @Data::jsonb, @CreatedBy, NOW())";
        var auditPayload = JsonSerializer.Serialize(new
        {
            request.ResolutionCode,
            request.ResolutionNote,
            request.Survey
        });
        await connection.ExecuteAsync(new CommandDefinition(insertAuditSql, new
        {
            Id = Guid.NewGuid(),
            EntityId = id,
            Data = auditPayload,
            CreatedBy = userId
        }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return new StatusTransitionResponse
        {
            Ok = true,
            Status = "closed",
            UpdatedAt = closed.Value.UpdatedAt,
            ClosedAt = closed.Value.ClosedAt
        };
    }

    public Task<AttachmentPresignResponse> CreatePresignedAttachmentAsync(Guid id, AttachmentPresignRequest request, Guid userId, CancellationToken cancellationToken)
    {
        _ = id;
        _ = userId;
        _ = cancellationToken;

        var key = $"crm/wi/{id}/att/{Guid.NewGuid():N}_{SanitizeFileName(request.FileName)}";
        var uploadUrl = $"https://storage.local/{Uri.EscapeDataString(key)}";

        return Task.FromResult(new AttachmentPresignResponse
        {
            S3Key = key,
            UploadUrl = uploadUrl,
            ExpiresInSeconds = 600
        });
    }

    public async Task<AttachmentFinalizeResponse?> FinalizeAttachmentAsync(Guid id, AttachmentFinalizeRequest request, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        const string insertAttachmentSql = @"INSERT INTO work_item_attachments (id, work_item_id, file_name, content_type, size, storage_key, url, created_by, created_at)
            VALUES (@Id, @WorkItemId, @FileName, @ContentType, @Size, @StorageKey, @Url, @CreatedBy, NOW())
            RETURNING id, file_name, content_type, size, storage_key, url";

        var attachmentId = Guid.NewGuid();
        var result = await connection.QuerySingleOrDefaultAsync<AttachmentRow>(new CommandDefinition(insertAttachmentSql, new
        {
            Id = attachmentId,
            WorkItemId = id,
            request.FileName,
            request.ContentType,
            request.Size,
            request.StorageKey,
            Url = GeneratePublicUrl(request.StorageKey),
            CreatedBy = userId
        }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return result is null
            ? null
            : new AttachmentFinalizeResponse
            {
                Id = result.Id,
                FileName = result.FileName,
                ContentType = result.ContentType,
                Size = result.Size,
                StorageKey = result.StorageKey,
                Url = result.Url
            };
    }

    public async Task<IReadOnlyCollection<CommentResponse>> GetCommentsAsync(Guid id, DateTimeOffset? after, int limit, bool includeInternal, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        var sql = @"SELECT id, work_item_id, author_id, body, is_internal, time_spent_minutes, created_at
            FROM work_item_comments
            WHERE work_item_id = @Id";
        if (!includeInternal)
        {
            sql += " AND is_internal = false";
        }
        if (after.HasValue)
        {
            sql += " AND created_at > @After";
        }
        sql += " ORDER BY created_at DESC LIMIT @Limit";

        var rows = await connection.QueryAsync<CommentRow>(new CommandDefinition(sql, new
        {
            Id = id,
            After = after?.UtcDateTime,
            Limit = limit
        }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return rows.Select(row => new CommentResponse
        {
            Id = row.Id,
            AuthorId = row.AuthorId,
            Body = row.Body,
            IsInternal = row.IsInternal,
            TimeSpentMinutes = row.TimeSpentMinutes,
            CreatedAt = row.CreatedAt
        }).ToArray();
    }

    public async Task<CommentResponse?> AddCommentAsync(Guid id, CommentCreateRequest request, Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        const string insertCommentSql = @"INSERT INTO work_item_comments (id, work_item_id, author_id, body, is_internal, created_at)
            VALUES (@Id, @WorkItemId, @AuthorId, @Body, @IsInternal, NOW())
            RETURNING id, work_item_id, author_id, body, is_internal, time_spent_minutes, created_at";

        var idValue = Guid.NewGuid();
        var row = await connection.QuerySingleOrDefaultAsync<CommentRow>(new CommandDefinition(insertCommentSql, new
        {
            Id = idValue,
            WorkItemId = id,
            AuthorId = userId,
            Body = request.Body,
            IsInternal = request.IsInternal
        }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return row is null
            ? null
            : new CommentResponse
            {
                Id = row.Id,
                AuthorId = row.AuthorId,
                Body = row.Body,
                IsInternal = row.IsInternal,
                TimeSpentMinutes = row.TimeSpentMinutes,
                CreatedAt = row.CreatedAt
            };
    }

    public async Task<IReadOnlyCollection<string>> AddTagsAsync(Guid id, IEnumerable<string> tags, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        const string insertSql = @"INSERT INTO work_item_tags (work_item_id, tag) VALUES (@WorkItemId, @Tag) ON CONFLICT DO NOTHING";
        foreach (var tag in tags)
        {
            await connection.ExecuteAsync(new CommandDefinition(insertSql, new { WorkItemId = id, Tag = tag }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false);
        }

        const string selectSql = "SELECT tag FROM work_item_tags WHERE work_item_id = @Id ORDER BY tag";
        var allTags = (await connection.QueryAsync<string>(new CommandDefinition(selectSql, new { Id = id }, transaction, cancellationToken: cancellationToken)).ConfigureAwait(false)).ToArray();

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return allTags;
    }

    public async Task<bool> RemoveTagAsync(Guid id, string tag, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        const string deleteSql = "DELETE FROM work_item_tags WHERE work_item_id = @Id AND tag = @Tag";
        var affected = await connection.ExecuteAsync(new CommandDefinition(deleteSql, new { Id = id, Tag = tag }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return affected > 0;
    }

    public async Task<IReadOnlyCollection<string>> SuggestTagsAsync(string query, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        const string sql = @"SELECT DISTINCT tag
            FROM (
                SELECT tag FROM tags WHERE tag ILIKE @Like
                UNION ALL
                SELECT tag FROM work_item_tags WHERE tag ILIKE @Like
            ) t
            ORDER BY tag
            LIMIT 20";

        var like = $"%{query}%";
        var tags = await connection.QueryAsync<string>(new CommandDefinition(sql, new { Like = like }, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return tags.ToArray();
    }

    public async Task<IReadOnlyCollection<AuditLogEntryResponse>> GetAuditLogAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var connection = await _connectionFactory.CreateOpenConnectionAsync(cancellationToken).ConfigureAwait(false);

        const string sql = @"SELECT id, entity, entity_id, action, data, created_by, created_at
            FROM audit_logs
            WHERE entity = 'work_item' AND entity_id = @Id
            ORDER BY created_at DESC
            LIMIT 100";

        var rows = await connection.QueryAsync<AuditRow>(new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken)).ConfigureAwait(false);

        return rows.Select(row => new AuditLogEntryResponse
        {
            Id = row.Id,
            Entity = row.Entity,
            EntityId = row.EntityId,
            Action = row.Action,
            Data = ParseJson(row.Data),
            CreatedBy = row.CreatedBy,
            CreatedAt = row.CreatedAt
        }).ToArray();
    }

    private static string SanitizeFileName(string fileName)
    {
        var cleaned = new string(fileName.Where(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-').ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "file" : cleaned;
    }

    private static string GeneratePublicUrl(string storageKey)
        => $"https://storage.local/{Uri.EscapeDataString(storageKey)}";

    private static object? ParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(json);
        }
        catch
        {
            return json;
        }
    }

    private static string CalculateSlaStatus(DateTimeOffset dueAt)
    {
        var now = DateTimeOffset.UtcNow;
        if (now > dueAt)
        {
            return "breached";
        }

        if (dueAt - now < TimeSpan.FromHours(12))
        {
            return "breach_soon";
        }

        return "ok";
    }

    private sealed record WorkItemRow
    {
        public Guid Id { get; init; }
        public Guid OrgId { get; init; }
        public string Type { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string? Description { get; init; }
        public string Priority { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public string Channel { get; init; } = string.Empty;
        public Guid? CategoryId { get; init; }
        public Guid? SubcategoryId { get; init; }
        public Guid? RequesterId { get; init; }
        public Guid? AssigneeId { get; init; }
        public Guid? DepartmentId { get; init; }
        public DateTimeOffset? DueAt { get; init; }
        public string? SlaStatus { get; init; }
        public long? SlaRemainingSeconds { get; init; }
    }

    private sealed record UserSummaryRow(Guid Id, string FullName, string? Email, string? Avatar);

    private sealed record LookupItemRow(Guid Id, string Name);

    private sealed record AttachmentRow
    {
        public Guid Id { get; init; }
        public string FileName { get; init; } = string.Empty;
        public string? ContentType { get; init; }
        public long Size { get; init; }
        public string StorageKey { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
    }

    private sealed record CommentRow
    {
        public Guid Id { get; init; }
        public Guid WorkItemId { get; init; }
        public Guid AuthorId { get; init; }
        public string Body { get; init; } = string.Empty;
        public bool IsInternal { get; init; }
        public int? TimeSpentMinutes { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }

    private sealed record AuditRow
    {
        public Guid Id { get; init; }
        public string Entity { get; init; } = string.Empty;
        public Guid EntityId { get; init; }
        public string Action { get; init; } = string.Empty;
        public string? Data { get; init; }
        public Guid CreatedBy { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }
}
