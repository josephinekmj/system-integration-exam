using System.Text.Json.Serialization;

namespace AIHelpDesk.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<AiJobStatus>))]

public enum AiJobStatus
{
    Queued,
    Processing,
    ReadyForReview,
    ManualHandling
}