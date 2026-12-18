namespace AIHelpDesk.Api.Processing;

public static class AiProcessingRegistration
{
    public static IServiceCollection AddAiProcessing(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AiProcessingOptions>().Bind(configuration.GetSection("AiProcessing"))
            .Validate(options => options.MaxAttempts > 0 && options.RequestTimeout > TimeSpan.Zero
                && options.RetryDelay > TimeSpan.Zero, "AI timeouts, retry delay and MaxAttempts must be positive.")
            .ValidateOnStart();
        services.AddHttpClient("Ai", client => client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<RabbitMqJobQueue>();
        services.AddSingleton<IAiJobPublisher>(provider => provider.GetRequiredService<RabbitMqJobQueue>());
        services.AddScoped<AiJobProcessor>();
        services.AddHostedService<AiJobWorker>();
        return services;
    }
}