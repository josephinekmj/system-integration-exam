using System.Text.Json.Serialization;
namespace AIHelpDesk.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<TicketCategory>))]
public enum TicketCategory
{
    Billing,
    Payment,
    HumanResources,
    Technical
}