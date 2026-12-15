namespace AIHelpDesk.Contracts.Messages;

public record AiJobCompleted(
    Guid JobId,
    Guid TicketId,
    AiJobStatus Status,
    string? Classification,
    string? DraftReply,
    string? ErrorReason,
    DateTime CompletedAt);