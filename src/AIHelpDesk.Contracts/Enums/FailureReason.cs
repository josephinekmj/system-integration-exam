using System.Text.Json.Serialization;

namespace AIHelpDesk.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<FailureReason>))]
public enum FailureReason
{
    SlowHang,
    InvalidJson,
    WrongSchema,
    RateLimited,
    ServerError
}