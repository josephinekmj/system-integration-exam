namespace AIHelpDesk.Contracts.Tickets;

public record TicketStatusResponse(
    Guid TicketId,
    Guid JobId,
    string Message,
    AiJobStatus Status,
    string? Classification,
    string? DraftReply,
    string? ErrorReason);