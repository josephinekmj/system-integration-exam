using AIHelpDesk.Contracts.Enums;

namespace AIHelpDesk.Contracts.Messages;

public record TriageFailed
{
    public required Guid JobId { get; init; }
    public required FailureReason Reason { get; init; }
    public string? ErrorMessage { get; init; }
    public required DateTimeOffset FailedAt { get; init; }
    public required int Attempts { get; init; }
}