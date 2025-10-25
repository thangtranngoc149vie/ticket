using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class CommentCreateRequest
{
    [Required]
    [StringLength(4000)]
    public string Body { get; init; } = string.Empty;

    public bool IsInternal { get; init; }
}
