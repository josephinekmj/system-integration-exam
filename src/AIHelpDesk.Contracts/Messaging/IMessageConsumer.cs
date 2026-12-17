namespace AIHelpDesk.Contracts.Messaging;

public interface IMessageConsumer
{
    Task StartConsumingAsync<T>(
        string queueName, Func<T, CancellationToken, Task> handler, CancellationToken ct = default)
            where T : class;
}