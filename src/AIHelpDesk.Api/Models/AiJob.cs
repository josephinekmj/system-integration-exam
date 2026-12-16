using System.Diagnostics.CodeAnalysis;
using AIHelpDesk.Contracts;

namespace AIHelpDesk.Api.Models;

public class AiJob
{
    public Guid Id { get; set; }
    public Guid TicketId { get; set; }
    public string? MessageId { get; set; }
    public SupportTicket? Ticket { get; set; }

    public AiJobStatus Status { get; set; } = AiJobStatus.Queued;
    public int Attempts { get; set; }

    public string? Classification { get; set; }
    public string? DraftReply { get; set; }
    public string? ErrorReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}