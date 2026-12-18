using System.Text.Json;
using AIHelpDesk.Contracts.Messages;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AIHelpDesk.Api.Processing;

public sealed class AiJobWorker(
    RabbitMqJobQueue queue,
    IServiceScopeFactory scopes,
    IOptions<AiProcessingOptions> configuration,
    ILogger<AiJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var channel = await queue.OpenChannelAsync(stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);
                var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) =>
                {
                    disconnected.TrySetResult();
                    return Task.CompletedTask;
                };
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<AiJobRequested>(delivery.Body.Span)
                            ?? throw new JsonException("Missing AI job message.");
                        logger.LogInformation("Received AI job {JobId} for ticket {TicketId}; redelivered: {Redelivered}",
                            message.JobId, message.TicketId, delivery.Redelivered);
                        using var scope = scopes.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<AiJobProcessor>().ProcessAsync(message, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
                    }
                    catch (JsonException exception)
                    {
                        logger.LogError(exception, "Invalid AI job envelope");
                        await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                    }
                    catch (Exception exception)
                    {
                        logger.LogWarning(exception, "AI delivery interrupted; reconnecting for redelivery");
                        disconnected.TrySetResult();
                    }
                };
                await channel.BasicConsumeAsync(configuration.Value.Queue, false, consumer, stoppingToken);
                await disconnected.Task.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "AI worker connection failed");
            }
            await Task.Delay(configuration.Value.RetryDelay, stoppingToken);
        }
    }
}