using System.Net;
using System.Text.Json;
using AIHelpDesk.Contracts;
using AIHelpDesk.Contracts.Enums;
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

    protected Task ExecuteSync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Worker is listening for AiJobRequested");
        return bus.PubSub.SubscribeAsync<AiJobRequested>("ai-worker", HandleSync, _ => { }, stoppingToken);
    }

    private async Task HandleAsync(AiJobRequested request, CancellationToken ct)
    {
        logger.LogInformation("Processing AI job {JobId} for ticket {TicketId}", request.JobId, request.TicketId);

        AiJobCompleted result;
        if (DateTime.UtcNow > request.Deadline)
        {
            result = Failed(request, FailureReason.SlowHang, "Deadline passed before the job was processed");
        }
        else
        {
            try
            {
                result = await CallAiAsync(request, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                result = Failed(request, ToFailureReason(ex), ex.Message);
            }
        }

        await bus.PubSub.PublishAsync(result, ct);
        logger.LogInformation("AI job {JobId} finished with status {Status} {FailureReason}",
            request.JobId, result.Status, result.FailureReason);
    }

    private Task HandleSync(AiJobRequested request, CancellationToken ct)
    {
        logger.LogInformation("Processing AI job {JobId} for ticket {TicketId}", request.JobId, request.TicketId);

        AiJobCompleted result;
        if (DateTime.UtcNow > request.Deadline)
        {
            result = Failed(request, FailureReason.SlowHang, "Deadline passed before the job was processed");
        }
        else
        {
            try
            {
                result = CallAiSync(request, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                result = Failed(request, ToFailureReason(ex), ex.Message);
            }
        }

        logger.LogInformation("AI job {JobId} finished with status {Status} {FailureReason}",
            request.JobId, result.Status, result.FailureReason);

        return bus.PubSub.PublishAsync(result, ct);
    }

    private async Task<AiJobCompleted> CallAiAsync(AiJobRequested request, CancellationToken ct)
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

        var categoryText = body.GetProperty("classification").GetString();
        if (!Enum.TryParse<TicketCategory>(categoryText, ignoreCase: true, out var category))
        {
            return Failed(request, FailureReason.WrongSchema, $"Unknown category '{categoryText}'");
        }

        return new AiJobCompleted(
            request.JobId, request.TicketId, AiJobStatus.ReadyForReview,
            category,
            body.GetProperty("confidence").GetDouble(),
            body.GetProperty("draftReply").GetString(),
            null, null, DateTime.UtcNow);
    }

    private AiJobCompleted CallAiSync(AiJobRequested request, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("AIMock");
        var url = "AIMock/AIMock/Success"
            + $"?id={request.JobId}"
            + $"&userId={Uri.EscapeDataString(request.UserId)}"
            + $"&createdAt={request.RequestedAt:O}"
            + $"&requestBody={Uri.EscapeDataString(request.Message)}";

        var json = client.GetStringAsync(url, ct).GetAwaiter().GetResult();

        // TODO (#9 Make validation): validate the AI answer before it is accepted.
        using var document = JsonDocument.Parse(json);
        var body = document.RootElement.GetProperty("responseBody");

        var categoryText = body.GetProperty("classification").GetString();
        if (!Enum.TryParse<TicketCategory>(categoryText, ignoreCase: true, out var category))
        {
            return Failed(request, FailureReason.WrongSchema, $"Unknown category '{categoryText}'");
        }

        return new AiJobCompleted(
            request.JobId, request.TicketId, AiJobStatus.ReadyForReview,
            category,
            body.GetProperty("confidence").GetDouble(),
            body.GetProperty("draftReply").GetString(),
            null, null, DateTime.UtcNow);
    }
    private static AiJobCompleted Failed(AiJobRequested request, FailureReason reason, string error) =>
        new(request.JobId, request.TicketId, AiJobStatus.ManualHandling,
            null, null, null, reason, error, DateTime.UtcNow);

    private static FailureReason ToFailureReason(Exception ex) => ex switch
    {
        TaskCanceledException => FailureReason.SlowHang,
        JsonException => FailureReason.InvalidJson,
        KeyNotFoundException or InvalidOperationException => FailureReason.WrongSchema,
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => FailureReason.RateLimited,
        _ => FailureReason.ServerError
    };
}