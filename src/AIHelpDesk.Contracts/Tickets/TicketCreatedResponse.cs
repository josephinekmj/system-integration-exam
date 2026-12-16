namespace AIHelpDesk.Contracts.Tickets;

public record TicketCreatedResponse(Guid TicketId, Guid JobId, AiJobStatus Status);