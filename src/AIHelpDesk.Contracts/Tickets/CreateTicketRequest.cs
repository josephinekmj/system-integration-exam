using System.ComponentModel.DataAnnotations;

namespace AIHelpDesk.Contracts.Tickets;

public class CreateTicketRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(4000)]
    public string Message { get; set; } = string.Empty;
}