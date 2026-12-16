namespace AIHelpDesk.Contracts.Messages;

public record AiJobRequested(Guid JobId, Guid TicketId, string Message, DateTime RequestedAt);