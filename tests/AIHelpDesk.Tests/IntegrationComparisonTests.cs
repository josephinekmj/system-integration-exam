using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIHelpDesk.Api.Processing;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Tickets;
using Microsoft.AspNetCore.Http;
using Xunit.Abstractions;

namespace AIHelpDesk.Tests;

public enum IntegrationVariant
{
    DirectHttp,
    RabbitMq
}

public sealed class DirectAndRabbitMqComparisonTests(RabbitMqFixture rabbit, ITestOutputHelper output)
    : IClassFixture<RabbitMqFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task ValidResponse_ReachesReadyForReview(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, (context, _) =>
            TicketFlowTestHost.WriteSuccessAsync(context, 1));

        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(ticket.TicketId, completed.TicketId);
        Assert.Equal(TicketCategory.Technical, completed.Category);
        Assert.Equal("Draft for human review", completed.DraftReply);
        Assert.Equal(1, completed.AttemptCount);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task SlowAi_ReceiptTiming(IntegrationVariant variant)
    {
        var aiStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseAi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = await StartAsync(variant, async (context, attempt) =>
        {
            aiStarted.TrySetResult();
            await releaseAi.Task.WaitAsync(context.RequestAborted);
            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });

        try
        {
            if (variant == IntegrationVariant.DirectHttp)
            {
                var post = host.Client.PostAsJsonAsync(Endpoint(variant), Request());
                await aiStarted.Task.WaitAsync(TimeSpan.FromSeconds(20));
                Assert.False(post.IsCompleted);
                releaseAi.TrySetResult();
                using var response = await post.WaitAsync(TimeSpan.FromSeconds(20));
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
                Assert.NotNull(ticket);
                await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
            }
            else
            {
                using var response = await host.Client.PostAsJsonAsync(Endpoint(variant), Request())
                    .WaitAsync(TimeSpan.FromSeconds(20));
                Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
                var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
                Assert.NotNull(ticket);
                await aiStarted.Task.WaitAsync(TimeSpan.FromSeconds(20));
                Assert.False(releaseAi.Task.IsCompleted);
                releaseAi.TrySetResult();
                await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
            }
        }
        finally
        {
            releaseAi.TrySetResult();
        }
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task Timeout_PreservesTicketAtAttemptLimit(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant,
            (context, _) => Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted),
            requestTimeout: TimeSpan.FromMilliseconds(300), maxAttempts: 2);
        var (response, ticket) = await PostAsync(host, variant, Request());

        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);
        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.Equal("AI timeout", completed.ErrorReason);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task TemporaryServerError_RetriesThenSucceeds(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, async (context, attempt) =>
        {
            if (attempt == 1)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            }

            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });
        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp, "")]
    [InlineData(IntegrationVariant.DirectHttp, "not-json")]
    [InlineData(IntegrationVariant.DirectHttp, "{}")]
    [InlineData(IntegrationVariant.RabbitMq, "")]
    [InlineData(IntegrationVariant.RabbitMq, "not-json")]
    [InlineData(IntegrationVariant.RabbitMq, "{}")]
    public async Task InvalidResponse_GoesToManualHandling(IntegrationVariant variant, string body)
    {
        await using var host = await StartAsync(variant, (context, _) => context.Response.WriteAsync(body));
        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Null(completed.DraftReply);
        Assert.NotNull(completed.ErrorReason);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task ResponseForAnotherTicket_GoesToManualHandling(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, (context, _) => context.Response.WriteAsJsonAsync(new
        {
            id = Guid.NewGuid(),
            responseBody = new
            {
                classification = "Technical",
                confidence = 0.9,
                draftReply = "Unrelated draft",
                status = "ReadyForReview"
            }
        }));
        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Null(completed.DraftReply);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task RateLimit_RetryAfterThenSucceeds(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, async (context, attempt) =>
        {
            if (attempt == 1)
            {
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = "1";
                return;
            }

            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });
        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(2, completed.AttemptCount);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task PersistentRateLimit_GoesToManualHandling(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, async (context, _) =>
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = "1";
            await context.Response.WriteAsJsonAsync(new { error = "quota" });
        }, maxAttempts: 2);
        var (response, ticket) = await PostAsync(host, variant, Request());
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal("AI rate limit", completed.ErrorReason);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task TenConcurrentTicketsGetUniqueIdsAndDrafts(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, async (context, _) =>
        {
            var id = context.Request.Query["id"].ToString();
            await context.Response.WriteAsJsonAsync(new
            {
                id,
                responseBody = new
                {
                    classification = "Technical",
                    confidence = 0.9,
                    draftReply = $"Draft for {id}",
                    status = "ReadyForReview"
                }
            }, context.RequestAborted);
        });

        var tickets = await Task.WhenAll(Enumerable.Range(1, 10).Select(async number =>
        {
            var (_, ticket) = await PostAsync(host, variant, new CreateTicketRequest
            {
                UserId = $"concurrent-{variant}-{number}",
                Message = $"Please help concurrent user {number}."
            });
            return ticket;
        }));

        Assert.Equal(10, tickets.Select(ticket => ticket.TicketId).Distinct().Count());
        foreach (var ticket in tickets)
        {
            var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
            Assert.Equal(TicketCategory.Technical, completed.Category);
            Assert.Equal($"Draft for {ticket.TicketId}", completed.DraftReply);
        }
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task MissingUserId_ReturnsBadRequest(IntegrationVariant variant)
    {
        await using var host = await StartAsync(variant, TicketFlowTestHost.WriteSuccessAsync);
        using var response = await host.Client.PostAsJsonAsync(Endpoint(variant),
            new { message = "I cannot sign in." }).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp)]
    [InlineData(IntegrationVariant.RabbitMq)]
    public async Task MaximumLengthMessage_IsPreserved(IntegrationVariant variant)
    {
        const string description = "The application disconnects while I am working. ";
        var message = string.Concat(Enumerable.Repeat(description, 100))[..4000];
        await using var host = await StartAsync(variant, TicketFlowTestHost.WriteSuccessAsync);
        var (_, ticket) = await PostAsync(host, variant, new CreateTicketRequest
        {
            UserId = $"long-{variant}",
            Message = message
        });

        var saved = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(message, saved.Message);
    }

    [Fact]
    public async Task FixedAiDelay_MeasuresVariants()
    {
        const int delayMilliseconds = 250;
        const int repetitions = 5;
        var rabbitReceipt = new List<double>();
        var rabbitReady = new List<double>();
        var directReceipt = new List<double>();
        var directReady = new List<double>();

        await using var rabbitHost = await StartAsync(IntegrationVariant.RabbitMq, async (context, attempt) =>
        {
            await Task.Delay(delayMilliseconds);
            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });
        await using var directHost = await StartAsync(IntegrationVariant.DirectHttp, async (context, attempt) =>
        {
            await Task.Delay(delayMilliseconds);
            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });

        await MeasureAsync(rabbitHost, IntegrationVariant.RabbitMq);
        await MeasureAsync(directHost, IntegrationVariant.DirectHttp);

        for (var i = 0; i < repetitions; i++)
        {
            await MeasureAsync(rabbitHost, IntegrationVariant.RabbitMq, rabbitReceipt, rabbitReady);
            await MeasureAsync(directHost, IntegrationVariant.DirectHttp, directReceipt, directReady);
        }

        output.WriteLine($"Fixed AI delay={delayMilliseconds} ms, repetitions={repetitions}");
        output.WriteLine($"RabbitMq receipt median={Median(rabbitReceipt):F1} ms span={Min(rabbitReceipt):F1}-{Max(rabbitReceipt):F1} ms; ready median={Median(rabbitReady):F1} ms span={Min(rabbitReady):F1}-{Max(rabbitReady):F1} ms");
        output.WriteLine($"DirectHttp receipt median={Median(directReceipt):F1} ms span={Min(directReceipt):F1}-{Max(directReceipt):F1} ms; ready median={Median(directReady):F1} ms span={Min(directReady):F1}-{Max(directReady):F1} ms");

        async Task MeasureAsync(TicketFlowTestHost host, IntegrationVariant variant,
            List<double>? receiptSamples = null, List<double>? readySamples = null)
        {
            var stopwatch = Stopwatch.StartNew();
            using var response = await host.Client.PostAsJsonAsync(Endpoint(variant), Request())
                .WaitAsync(TimeSpan.FromSeconds(20));
            var receipt = stopwatch.Elapsed;
            Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);
            var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
            Assert.NotNull(ticket);
            await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
            var ready = stopwatch.Elapsed;
            receiptSamples?.Add(receipt.TotalMilliseconds);
            readySamples?.Add(ready.TotalMilliseconds);
        }
    }

    private async Task<TicketFlowTestHost> StartAsync(IntegrationVariant variant,
        Func<HttpContext, int, Task> respond, TimeSpan? requestTimeout = null, int maxAttempts = 3)
    {
        var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, respond, requestTimeout, maxAttempts,
            startWorker: variant == IntegrationVariant.RabbitMq);
        return host;
    }

    private static async Task<(HttpResponseMessage Response, TicketCreatedResponse Ticket)> PostAsync(
        TicketFlowTestHost host, IntegrationVariant variant, CreateTicketRequest request)
    {
        var response = await host.Client.PostAsJsonAsync(Endpoint(variant), request)
            .WaitAsync(TimeSpan.FromSeconds(20));
        var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
        Assert.NotNull(ticket);
        return (response, ticket);
    }

    private static string Endpoint(IntegrationVariant variant) =>
        variant == IntegrationVariant.DirectHttp ? "/api/tickets/direct" : "/api/tickets";

    private static HttpStatusCode ExpectedReceiptStatus(IntegrationVariant variant) =>
        variant == IntegrationVariant.DirectHttp ? HttpStatusCode.OK : HttpStatusCode.Accepted;

    private static CreateTicketRequest Request() => new()
    {
        UserId = "comparison-user",
        Message = "Please help me access my account."
    };

    private static double Median(List<double> values)
    {
        var ordered = values.Order().ToArray();
        return ordered.Length % 2 == 0
            ? (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]) / 2
            : ordered[ordered.Length / 2];
    }

    private static double Min(List<double> values) => values.Min();
    private static double Max(List<double> values) => values.Max();

    [Theory]
    [InlineData(IntegrationVariant.DirectHttp, false)]
    [InlineData(IntegrationVariant.DirectHttp, true)]
    [InlineData(IntegrationVariant.RabbitMq, false)]
    [InlineData(IntegrationVariant.RabbitMq, true)]
    public async Task TenConcurrentFullFlow_Measures(IntegrationVariant variant, bool sameUserId)
    {
    const int aiDelayMilliseconds = 250;
    const int repetitions = 5;
    var receiptSamples = new List<double>();
    var readySamples = new List<double>();

    await RunOnceAsync(variant, sameUserId, aiDelayMilliseconds, measured: false);
    for (var i = 0; i < repetitions; i++)
    {
        var (receipt, ready) = await RunOnceAsync(variant, sameUserId, aiDelayMilliseconds, measured: true);
        receiptSamples.Add(receipt);
        readySamples.Add(ready);
    }

    var scenario = sameUserId ? "same user ID" : "different user IDs";
    output.WriteLine($"{variant} / {scenario}: AI delay={aiDelayMilliseconds} ms, warmups=1, repetitions={repetitions}");
    output.WriteLine($"{variant} all receipts median={Median(receiptSamples):F1} ms span={Min(receiptSamples):F1}-{Max(receiptSamples):F1} ms");
    output.WriteLine($"{variant} all ReadyForReview median={Median(readySamples):F1} ms span={Min(readySamples):F1}-{Max(readySamples):F1} ms");
    output.WriteLine($"{variant} RabbitMQ worker: single active consumer, prefetch=1 (one job at a time)");
    }

    private async Task<(double ReceiptMs, double ReadyMs)> RunOnceAsync(
    IntegrationVariant variant, bool sameUserId, int aiDelayMilliseconds, bool measured)
    {
    await using var host = await StartAsync(variant, async (context, attempt) =>
    {
        await Task.Delay(aiDelayMilliseconds);
        var id = context.Request.Query["id"].ToString();
        await context.Response.WriteAsJsonAsync(new
        {
            id,
            responseBody = new
            {
                classification = "Technical",
                confidence = 0.9,
                draftReply = $"Draft for {id}",
                status = "ReadyForReview"
            }
        }, context.RequestAborted);
    });

    var requests = Enumerable.Range(1, 10).Select(number => new CreateTicketRequest
    {
        UserId = sameUserId ? "shared-user" : $"full-flow-user-{number}",
        Message = $"Full flow message {number}"
    }).ToArray();

    var stopwatch = Stopwatch.StartNew();
    var receiptTimes = new double[requests.Length];
    var readyTimes = new double[requests.Length];
    var flows = requests.Select((request, index) => RunOneAsync(request, index)).ToArray();
    await Task.WhenAll(flows);
    var result = (receiptTimes.Max(), readyTimes.Max());
    Assert.Equal(10, receiptTimes.Length);
    Assert.True(receiptTimes.All(value => value > 0));
    Assert.True(readyTimes.All(value => value > 0));
    return (result.Item1, result.Item2);

    async Task RunOneAsync(CreateTicketRequest request, int index)
    {
        using var response = await host.Client.PostAsJsonAsync(Endpoint(variant), request)
            .WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(ExpectedReceiptStatus(variant), response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
        Assert.NotNull(ticket);
        receiptTimes[index] = stopwatch.Elapsed.TotalMilliseconds;

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        readyTimes[index] = stopwatch.Elapsed.TotalMilliseconds;
        Assert.Equal(TicketCategory.Technical, completed.Category);
        Assert.Equal($"Draft for {ticket.TicketId}", completed.DraftReply);
    }
    }
}
