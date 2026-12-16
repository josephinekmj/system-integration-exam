using AIHelpDesk.Contracts;
using AIHelpDesk.Contracts.Messages;
using Data.AIHelpDeskDBContext;
using EasyNetQ;

namespace AIHelpDesk.Api.Messaging;

public class AiJobCompletedConsumer(
    IBus bus,
    IServiceScopeFactory scopeFactory,
    ILogger<AiJobCompletedConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await bus.PubSub.SubscribeAsync<AiJobCompleted>("helpdesk-api", HandleAsync, _ => { }, stoppingToken);
        logger.LogInformation("API is listening for AiJobCompleted");
    }

    private async Task HandleAsync(AiJobCompleted message, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>();

        var job = await db.AiJobs.FindAsync([message.JobId], ct);
        if (job is null)
        {
            logger.LogWarning("AI job {JobId} was not found", message.JobId);
            return;
        }

        if (job.Status is AiJobStatus.ReadyForReview or AiJobStatus.ManualHandling)
        {
            logger.LogInformation("AI job {JobId} is already finished, ignoring duplicate", message.JobId);
            return;
        }

        job.Status = message.Status;
        job.Classification = message.Classification;
        job.DraftReply = message.DraftReply;
        job.ErrorReason = message.ErrorReason;
        job.CompletedAt = message.CompletedAt;
        job.Attempts++;

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Ticket {TicketId} updated to {Status}", message.TicketId, message.Status);
    }
}