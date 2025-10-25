namespace Ticket.Api.Models.Responses;

public sealed class ProcessingUpdateResponse
{
    public Guid CommentId { get; init; }
    public int AddedAttachments { get; init; }
    public int TimeSpentTotal { get; init; }
}
