namespace AIHelpDesk.Contracts.Messages;

public record AiJobRequested(
    Guid JobId,
    Guid TicketId,
    string UserId,
    string Message,
    DateTime RequestedAt,
    DateTime Deadline);