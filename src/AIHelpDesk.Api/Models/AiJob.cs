using AIHelpDesk.Contracts.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace AIHelpDesk.Api.Models;

public class AiJob
{
    public Guid Id { get; set; }
    public Guid TicketId { get; set; }
    public string? MessageId { get; set; }
    public SupportTicket? Ticket { get; set; }

    public AiJobStatus Status { get; set; } = AiJobStatus.Queued;
    [Column("Attempts")]
    public int AttemptCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }

    public TicketCategory? Category { get; set; }
    public double? Confidence { get; set; }
    public string? DraftReply { get; set; }

    public FailureReason? FailureReason { get; set; }
    public string? ErrorReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}