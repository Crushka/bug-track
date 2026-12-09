using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BugTrack.Api.DTOs.Tickets;

public sealed class UpdateTicketRequest
{
    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Priority { get; set; }

    [Required]
    public DateOnly? Deadline { get; set; }

    public List<string> ReproSteps { get; set; } = [];
    public List<Guid> RemoveAttachmentIds { get; set; } = [];
    public List<IFormFile> Files { get; set; } = [];
}