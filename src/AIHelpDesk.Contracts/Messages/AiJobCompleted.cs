using AIHelpDesk.Contracts.Enums;

namespace AIHelpDesk.Contracts.Messages;

public record AiJobCompleted(
    Guid JobId,
    Guid TicketId,
    AiJobStatus Status,
    TicketCategories? Category,
    double? Confidence,
    string? DraftReply,
    FailureReason? FailureReason,
    string? ErrorReason,
    DateTime CompletedAt);