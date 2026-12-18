using System.Text.Json;
using AIHelpDesk.Contracts.Messages;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace AIHelpDesk.Api.Processing;

public interface IAiJobPublisher
{
    Task PublishAsync(AiJobRequested message, CancellationToken cancellationToken);
}

public sealed class RabbitMqJobQueue(IOptions<AiProcessingOptions> configuration) : IAiJobPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim connectionLock = new(1, 1);
    private IConnection? connection;

    public async Task<IChannel> OpenChannelAsync(CancellationToken cancellationToken)
    {
        await connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (connection is null || !connection.IsOpen)
            {
                if (connection is not null)
                    await connection.DisposeAsync();
                connection = await new ConnectionFactory
                {
                    Uri = new Uri(configuration.Value.RabbitMqUri),
                    AutomaticRecoveryEnabled = false
                }.CreateConnectionAsync(cancellationToken);
            }
            var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            await channel.QueueDeclareAsync(configuration.Value.Queue, durable: true, exclusive: false,
                autoDelete: false, arguments: new Dictionary<string, object?> { ["x-single-active-consumer"] = true },
                cancellationToken: cancellationToken);
            return channel;
        }
        finally
        {
            connectionLock.Release();
        }
    }

    public async Task PublishAsync(AiJobRequested message, CancellationToken cancellationToken)
    {
        await using var channel = await OpenChannelAsync(cancellationToken);
        await channel.BasicPublishAsync("", configuration.Value.Queue, mandatory: true,
            new BasicProperties { Persistent = true, ContentType = "application/json", MessageId = message.JobId.ToString() },
            JsonSerializer.SerializeToUtf8Bytes(message), cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (connection is not null)
            await connection.DisposeAsync();
        connectionLock.Dispose();
    }
}