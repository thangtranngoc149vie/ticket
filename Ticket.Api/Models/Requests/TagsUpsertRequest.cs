using System.ComponentModel.DataAnnotations;

namespace Ticket.Api.Models.Requests;

public sealed class TagsUpsertRequest
{
    [Required]
    [MinLength(1)]
    public IReadOnlyCollection<string> Tags { get; init; } = Array.Empty<string>();
}
