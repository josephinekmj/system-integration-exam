using AIHelpDesk.Contracts.Enums;

namespace AIHelpDesk.Contracts.Messages;

public record TriageSucceeded
{
    public required Guid JobId { get; init; }
    public required TicketCategories Category { get; init; }
    public required string DraftReply { get; init; }
    public required double Confidence { get; init; }
    public required DateTimeOffset CompletedAt { get; init; }

}