using System.Text.Json;
using System.Text.Json.Serialization;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Contracts.Enums;

namespace Data.Validation;

public class Validation
{
    public async Task<AiJobStatus> Validate(string jsonObject)
    {
        var jsonDocument = JsonDocument.Parse(jsonObject);

        var root = jsonDocument.RootElement;
        var body = root.GetProperty("responseBody");
        var status = body.GetProperty("status").GetString();

        if(!IsValidEnum<AiJobStatus>(status))
            return AiJobStatus.ManualHandling;

        return AiJobStatus.ReadyForReview;
    }

    private static bool IsValidEnum<TEnum>(string? value)
        where TEnum : struct, Enum
    {
        return !string.IsNullOrWhiteSpace(value)
            && Enum.TryParse<TEnum>(value, true, out var result)
            && Enum.IsDefined(typeof(TEnum), result);
    }
}