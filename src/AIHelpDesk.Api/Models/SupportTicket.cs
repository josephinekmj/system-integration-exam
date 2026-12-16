namespace AIHelpDesk.Api.Models;

public class SupportTicket
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public AiJob? AiJob { get; set; }
}