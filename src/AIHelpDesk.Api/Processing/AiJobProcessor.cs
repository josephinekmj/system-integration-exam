using System.Globalization;
using System.Net;
using System.Text.Json;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Messages;
using AIHelpDesk.Api.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AIHelpDesk.Api.Processing;

public sealed class AiJobProcessor(
    AIHelpDeskDBContext database,
    IHttpClientFactory clients,
    IOptions<AiProcessingOptions> configuration)
{
    public async Task ProcessAsync(AiJobRequested message, CancellationToken cancellationToken)
    {
        var job = await database.AiJobs.Include(job => job.Ticket)
            .SingleAsync(job => job.Id == message.JobId, cancellationToken);
        if (job.TicketId != message.TicketId || job.Ticket is null)
            throw new InvalidOperationException("AI message does not match the stored ticket.");
        if (job.Status is AiJobStatus.ReadyForReview or AiJobStatus.ManualHandling)
            return;

        var options = configuration.Value;
        using var client = clients.CreateClient("Ai");
        while (job.AttemptCount < options.MaxAttempts)
        {
            if (job.NextAttemptAt is { } nextAttempt)
            {
                var delay = nextAttempt - DateTime.UtcNow;
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, cancellationToken);
            }

            job.AttemptCount++;
            job.Status = AiJobStatus.Processing;
            job.NextAttemptAt = null;
            await database.SaveChangesAsync(cancellationToken);

            var retryDelay = options.RetryDelay;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.RequestTimeout);
            try
            {
                var uri = QueryHelpers.AddQueryString(options.Endpoint, new Dictionary<string, string?>
                {
                    ["id"] = job.TicketId.ToString(),
                    ["userId"] = job.Ticket.UserId,
                    ["createdAt"] = job.Ticket.CreatedAt.ToString("O", CultureInfo.InvariantCulture),
                    ["requestBody"] = job.Ticket.Message
                });
                using var response = await client.GetAsync(uri, timeout.Token);
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    job.ErrorReason = "AI rate limit";
                    var retryAfter = response.Headers.RetryAfter;
                    var requestedDelay = retryAfter?.Delta ??
                        (retryAfter?.Date is { } retryDate ? retryDate - DateTimeOffset.UtcNow : TimeSpan.Zero);
                    if (requestedDelay > retryDelay)
                        retryDelay = requestedDelay;
                }
                else if (response.StatusCode == HttpStatusCode.RequestTimeout || (int)response.StatusCode >= 500)
                {
                    job.ErrorReason = $"AI HTTP {(int)response.StatusCode}";
                }
                else if (!response.IsSuccessStatusCode)
                {
                    Complete(job, AiJobStatus.ManualHandling, $"AI HTTP {(int)response.StatusCode}");
                    await database.SaveChangesAsync(cancellationToken);
                    return;
                }
                else
                {
                    var body = await response.Content.ReadAsStringAsync(timeout.Token);
                    ApplyResponse(job, body);
                    await database.SaveChangesAsync(cancellationToken);
                    return;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                job.ErrorReason = "AI timeout";
            }
            catch (HttpRequestException)
            {
                job.ErrorReason = "AI unavailable";
            }

            if (job.AttemptCount < options.MaxAttempts)
            {
                job.NextAttemptAt = DateTime.UtcNow + retryDelay;
                await database.SaveChangesAsync(cancellationToken);
            }
        }

        Complete(job, AiJobStatus.ManualHandling, job.ErrorReason ?? "AI attempt limit reached");
        await database.SaveChangesAsync(cancellationToken);
    }

    private static void ApplyResponse(AiJob job, string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var output = root.GetProperty("responseBody");
            var classification = output.GetProperty("classification").GetString();
            var draft = output.GetProperty("draftReply").GetString();
            var confidence = output.GetProperty("confidence").GetDouble();
            if (root.GetProperty("id").GetString() == job.TicketId.ToString()
                && output.GetProperty("status").GetString() == "ReadyForReview"
                && Enum.TryParse<TicketCategory>(classification, ignoreCase: true, out var category)
                && Enum.IsDefined(category) && confidence >= 0 && confidence <= 1
                && !string.IsNullOrWhiteSpace(draft))
            {
                job.Category = category;
                job.Confidence = confidence;
                job.DraftReply = draft;
                Complete(job, AiJobStatus.ReadyForReview, null);
                return;
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
        }
        Complete(job, AiJobStatus.ManualHandling, "Empty, invalid or mismatched AI response");
    }

    private static void Complete(AiJob job, AiJobStatus status, string? error)
    {
        job.Status = status;
        job.ErrorReason = error;
        job.NextAttemptAt = null;
        job.CompletedAt = DateTime.UtcNow;
    }
}