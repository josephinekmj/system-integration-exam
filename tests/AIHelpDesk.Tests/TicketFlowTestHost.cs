using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using AIHelpDesk.Api.Controllers;
using AIHelpDesk.Api.Models;
using AIHelpDesk.Api.Processing;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Tickets;
using AIHelpDesk.Api.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Testcontainers.RabbitMq;

namespace AIHelpDesk.Tests;

public sealed class RabbitMqFixture : IAsyncLifetime
{
    private readonly RabbitMqContainer container = new RabbitMqBuilder("rabbitmq:4.1-alpine")
        .WithUsername("test").WithPassword("test-password").Build();

    public string ConnectionString => container.GetConnectionString();
    public Task InitializeAsync() => container.StartAsync();
    public async Task DisposeAsync() => await container.DisposeAsync();
}

internal sealed class TicketFlowTestHost : IAsyncDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"helpdesk-flow-{Guid.NewGuid():N}");
    private readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private WebApplication? ai;
    private WebApplication? api;
    private AiJobWorker? worker;
    private int callCount;
    public string QueueName { get; } = $"test-ai-{Guid.NewGuid():N}";
    public Channel<Guid> AiCalls { get; } = Channel.CreateUnbounded<Guid>();
    public int CallCount => Volatile.Read(ref callCount);
    public HttpClient Client { get; private set; } = null!;
    public IServiceProvider Services => api!.Services;

    public async Task StartAsync(string broker, Func<HttpContext, int, Task> respond,
        TimeSpan? requestTimeout = null, int maxAttempts = 3, bool startWorker = true)
    {
        Directory.CreateDirectory(directory);
        var aiBuilder = WebApplication.CreateBuilder();
        aiBuilder.Logging.ClearProviders();
        aiBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        ai = aiBuilder.Build();
        ai.MapGet("/AIMock/AIMock/Success", async context =>
        {
            var attempt = Interlocked.Increment(ref callCount);
            AiCalls.Writer.TryWrite(Guid.Parse(context.Request.Query["id"].ToString()));
            await respond(context, attempt);
        });
        await ai.StartAsync();

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiProcessing:RabbitMqUri"] = broker,
            ["AiProcessing:Queue"] = QueueName,
            ["AiProcessing:Endpoint"] = ai.Urls.Single() + "/AIMock/AIMock/Success",
            ["AiProcessing:MaxAttempts"] = maxAttempts.ToString(),
            ["AiProcessing:RequestTimeout"] = (requestTimeout ?? TimeSpan.FromSeconds(15)).ToString(),
            ["AiProcessing:RetryDelay"] = "00:00:00.100"
        });
        builder.Services.AddDbContext<AIHelpDeskDBContext>(options =>
            options.UseSqlite($"Data Source={Path.Combine(directory, "tickets.db")};Pooling=False"));
        builder.Services.AddControllers().AddApplicationPart(typeof(AIHelpDeskController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddAiProcessing(builder.Configuration);
        var workerRegistration = builder.Services.Single(service => service.ImplementationType == typeof(AiJobWorker));
        builder.Services.Remove(workerRegistration);
        api = builder.Build();
        api.MapControllers();
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>().Database.EnsureCreatedAsync();
        await api.StartAsync();
        Client = api.GetTestClient();
        if (startWorker)
            await StartWorkerAsync();
    }

    public async Task StartWorkerAsync()
    {
        worker = ActivatorUtilities.CreateInstance<AiJobWorker>(Services);
        await worker.StartAsync(CancellationToken.None);
    }

    public async Task StopWorkerAsync()
    {
        if (worker is not null)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await worker.StopAsync(timeout.Token);
            worker.Dispose();
            worker = null;
        }
    }

    public async Task<TicketStatusResponse> WaitForStatusAsync(Guid ticketId, AiJobStatus status)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(20));
        do
        {
            var ticket = await Client.GetFromJsonAsync<TicketStatusResponse>($"/api/tickets/{ticketId}", json, timeout.Token);
            if (ticket?.Status == status)
                return ticket;
        } while (await timer.WaitForNextTickAsync(timeout.Token));
        throw new TimeoutException($"Ticket {ticketId} did not reach {status}.");
    }

    public async Task<AiJob> ReadJobAsync(Guid jobId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AIHelpDeskDBContext>().AiJobs
            .AsNoTracking().SingleAsync(job => job.Id == jobId);
    }

    public static Task WriteSuccessAsync(HttpContext context, int attempt) => context.Response.WriteAsJsonAsync(new
    {
        id = context.Request.Query["id"].ToString(),
        responseBody = new { classification = "Technical", confidence = 0.9, draftReply = "Draft for human review", status = "ReadyForReview" }
    }, context.RequestAborted);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await StopWorkerAsync();
        }
        finally
        {
            Client?.Dispose();
            if (api is not null)
                await api.DisposeAsync();
            if (ai is not null)
                await ai.DisposeAsync();
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}