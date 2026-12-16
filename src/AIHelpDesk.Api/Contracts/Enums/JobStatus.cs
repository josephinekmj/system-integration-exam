using System.Text.Json.Serialization;

namespace AIHelpDesk.Api.Contracts.Enums;

public enum JobStatus
{
    Queued,
    AwaitingReview,
    Invalid,
    TimedOut,
    Failed
}