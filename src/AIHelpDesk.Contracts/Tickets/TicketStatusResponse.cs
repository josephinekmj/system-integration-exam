using AIHelpDesk.Contracts.Enums;

namespace AIHelpDesk.Contracts.Tickets;

public record TicketStatusResponse(
    Guid TicketId,
    Guid JobId,
    string Message,
    AiJobStatus Status,
    TicketCategory? Category,
    double? Confidence,
    string? DraftReply,
    FailureReason? FailureReason,
    string? ErrorReason,
    int AttemptCount = 0);
