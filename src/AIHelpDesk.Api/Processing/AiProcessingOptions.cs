namespace AIHelpDesk.Api.Processing;

public sealed class AiProcessingOptions
{
    public string RabbitMqUri { get; set; } = "amqp://helpdesk:helpdesk-local@localhost:5672/";
    public string Queue { get; set; } = "helpdesk.ai-jobs";
    public string Endpoint { get; set; } = "http://localhost:5000/AIMock/AIMock/Success";
    public int MaxAttempts { get; set; } = 3;
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);
}