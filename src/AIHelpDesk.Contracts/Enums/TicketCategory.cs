using System.Text.Json.Serialization;
namespace AIHelpDesk.Contracts.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<TicketCategories>))]
public enum TicketCategories
{
    Billing,
    Payment,
    HumanRessources,
    Technical
}