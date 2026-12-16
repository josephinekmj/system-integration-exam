namespace AIHelpDesk.Contracts.Messages;

public record TriageRequested
{
    public required Guid JobId { get; init; }
    public required Guid TicketId { get; init; }
    public required string Subject { get; init; }
    public required string Body { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
    public required DateTimeOffset Deadline { get; init; }
}
