namespace Ticket.Api.Models.Responses;

public sealed class CommentResponse
{
    public Guid Id { get; init; }
    public Guid AuthorId { get; init; }
    public string Body { get; init; } = string.Empty;
    public bool IsInternal { get; init; }
    public int? TimeSpentMinutes { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
