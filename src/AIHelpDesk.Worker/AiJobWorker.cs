using System.Text.Json;
using AIHelpDesk.Contracts;
using AIHelpDesk.Contracts.Messages;
using EasyNetQ;

namespace AIHelpDesk.Worker;

public class AiJobWorker(IBus bus, IHttpClientFactory httpClientFactory, ILogger<AiJobWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await bus.PubSub.SubscribeAsync<AiJobRequested>("ai-worker", HandleAsync, _ => { }, stoppingToken);
        logger.LogInformation("Worker is listening for AiJobRequested");
    }

    private async Task HandleAsync(AiJobRequested request, CancellationToken ct)
    {
        logger.LogInformation("Processing AI job {JobId} for ticket {TicketId}", request.JobId, request.TicketId);

        AiJobCompleted result;
        try
        {
            var client = httpClientFactory.CreateClient("AIMock");
            var url = "AIMock/AIMock/Success"
                + $"?id={request.JobId}"
                + $"&userId={Uri.EscapeDataString(request.UserId)}"
                + $"&createdAt={request.RequestedAt:O}"
                + $"&requestBody={Uri.EscapeDataString(request.Message)}";

            var json = await client.GetStringAsync(url, ct);

            // TODO (#9 Make validation): validate the AI answer before it is accepted.
            using var document = JsonDocument.Parse(json);
            var body = document.RootElement.GetProperty("responseBody");

            result = new AiJobCompleted(
                request.JobId, request.TicketId, AiJobStatus.ReadyForReview,
                body.GetProperty("classification").GetString(),
                body.GetProperty("message").GetString(),
                null, DateTime.UtcNow);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "AI call failed for job {JobId}", request.JobId);

            result = new AiJobCompleted(
                request.JobId, request.TicketId, AiJobStatus.ManualHandling,
                null, null, ex.Message, DateTime.UtcNow);
        }

        await bus.PubSub.PublishAsync(result, ct);
        logger.LogInformation("AI job {JobId} finished with status {Status}", request.JobId, result.Status);
    }
}