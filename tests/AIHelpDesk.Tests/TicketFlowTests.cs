using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIHelpDesk.Api.Processing;
using AIHelpDesk.Contracts.Enums;
using AIHelpDesk.Contracts.Tickets;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace AIHelpDesk.Tests;

public sealed class TicketFlowTests(RabbitMqFixture rabbit, ITestOutputHelper output) : IClassFixture<RabbitMqFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes()
    {
        var aiResponseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, attempt) =>
        {
            await aiResponseGate.Task.WaitAsync(context.RequestAborted);
            await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });
        var request = new CreateTicketRequest { UserId = "timelock-user", Message = "I cannot access my account." };
        var elapsed = Stopwatch.StartNew();
        TicketCreatedResponse ticket;

        try
        {
            using var response = await host.Client.PostAsJsonAsync("/api/tickets", request)
                .WaitAsync(TimeSpan.FromSeconds(20));
            var receiptTime = elapsed.Elapsed;
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            ticket = (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json))!;
            Assert.NotNull(ticket);
            Assert.NotEqual(Guid.Empty, ticket.TicketId);
            var receivedTicketId = await host.AiCalls.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
            Assert.Equal(ticket.TicketId, receivedTicketId);
            Assert.False(aiResponseGate.Task.IsCompleted);
            var pendingJob = await host.ReadJobAsync(ticket.JobId);
            Assert.Equal(AiJobStatus.Processing, pendingJob.Status);
            Assert.Equal(1, pendingJob.AttemptCount);
            Assert.Null(pendingJob.CompletedAt);
            output.WriteLine($"Ticket receipt: {receiptTime.TotalMilliseconds:F1} ms; AI response still held.");
        }
        finally
        {
            aiResponseGate.TrySetResult();
        }

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        output.WriteLine($"Final status: {elapsed.Elapsed.TotalMilliseconds:F1} ms from POST (includes test-controlled hold).");
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(request.Message, completed.Message);
        Assert.Equal("Draft for human review", completed.DraftReply);
        Assert.Equal(TicketCategory.Technical, completed.Category);
        Assert.Equal(0.9, completed.Confidence);
        Assert.Equal(1, completed.AttemptCount);
        Assert.Null(completed.ErrorReason);
    }

[Fact]
public async Task TenConcurrentTickets_EachReceivesItsOwnAiResult()
{
    await using var host = new TicketFlowTestHost();
    await host.StartAsync(rabbit.ConnectionString, (context, attempt) =>
    {
        var ticketId = context.Request.Query["id"].ToString();
        var message = context.Request.Query["requestBody"].ToString();
        var category = message.Contains("invoice") ? "Billing" : "Technical";

        return context.Response.WriteAsJsonAsync(new
        {
            id = ticketId,
            responseBody = new
            {
                classification = category,
                confidence = 0.9,
                draftReply = $"Draft for ticket {ticketId}",
                status = "ReadyForReview"
            }
        }, context.RequestAborted);
    });

    var requests = Enumerable.Range(1, 10).Select(number => new CreateTicketRequest
    {
        UserId = $"concurrent-user-{number}",
        Message = number % 2 == 0
            ? $"User {number}: my invoice is wrong."
            : $"User {number}: I cannot log in."
    }).ToList();

    var created = await Task.WhenAll(requests.Select(async request =>
    {
        using var response = await host.Client.PostAsJsonAsync("/api/tickets", request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var ticket = (await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json))!;
        return (ticket, request);
    }));

    Assert.Equal(10, created.Select(item => item.ticket.TicketId).Distinct().Count());

    foreach (var (ticket, request) in created)
    {
        var result = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);

        Assert.Equal(ticket.JobId, result.JobId);
        Assert.Equal(request.Message, result.Message);
        Assert.Equal($"Draft for ticket {ticket.TicketId}", result.DraftReply);
        Assert.Equal(
            request.Message.Contains("invoice") ? TicketCategory.Billing : TicketCategory.Technical,
            result.Category);
    }
}

    [Fact]
    public async Task CreateTicket_PublishesToRabbitMq_AndWorkerReceivesSameTicket()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, TicketFlowTestHost.WriteSuccessAsync, startWorker: false);

        var ticket = await CreateTicketAsync(host);

        await using var channel = await host.Services.GetRequiredService<RabbitMqJobQueue>()
            .OpenChannelAsync(CancellationToken.None);
        Assert.Equal(1u, await channel.MessageCountAsync(host.QueueName));
        Assert.Equal(0, host.CallCount);
        await host.StartWorkerAsync();
        Assert.Equal(ticket.TicketId, await host.AiCalls.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20)));
        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(1, completed.AttemptCount);
        Assert.Equal(0u, await channel.MessageCountAsync(host.QueueName));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("{}")]
    [InlineData("{\"responseBody\":{}}")]
    public async Task ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(string body)
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, (context, _) => context.Response.WriteAsync(body));

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal("Please help me access my account.", completed.Message);
        Assert.Equal(1, completed.AttemptCount);
        Assert.Equal(1, host.CallCount);
        Assert.Null(completed.DraftReply);
        Assert.NotNull(completed.ErrorReason);
    }

    [Fact]
    public async Task ProcessJob_WithTimeout_StopsAtMaxAttemptsAndPreservesTicket()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString,
            (context, _) => Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted),
            requestTimeout: TimeSpan.FromMilliseconds(300), maxAttempts: 2);

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.Equal("AI timeout", completed.ErrorReason);
        Assert.Null(completed.DraftReply);
    }

    [Fact]
    public async Task ProcessJob_WithPersistentServerError_StopsAtMaxAttempts()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, (context, _) =>
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        });

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(3, completed.AttemptCount);
        Assert.Equal(3, host.CallCount);
        Assert.Equal("AI HTTP 503", completed.ErrorReason);
    }

    [Fact]
    public async Task ProcessJob_WithRateLimit_WaitsForRetryAfterThenSucceeds()
    {
        var firstResponseTime = 0L;
        var secondRequestTime = 0L;
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, attempt) =>
        {
            if (attempt == 1)
            {
                firstResponseTime = Stopwatch.GetTimestamp();
                context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.Response.Headers.RetryAfter = "1";
            }
            else
            {
                secondRequestTime = Stopwatch.GetTimestamp();
                await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
            }
        });

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.True(Stopwatch.GetElapsedTime(firstResponseTime, secondRequestTime) >= TimeSpan.FromSeconds(1));
        Assert.Null(completed.ErrorReason);
    }

    [Fact]
    public async Task ProcessJob_AfterWorkerRestart_RedeliversWithPersistedAttemptCount()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, attempt) =>
        {
            if (attempt == 1)
                await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
            else
                await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        }, maxAttempts: 2);
        var ticket = await CreateTicketAsync(host);
        Assert.Equal(ticket.TicketId, await host.AiCalls.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.Equal(1, (await host.ReadJobAsync(ticket.JobId)).AttemptCount);

        await host.StopWorkerAsync();
        await host.StartWorkerAsync();

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
    }

    [Fact]
    public async Task ProcessJob_WithResponseForAnotherTicket_UsesManualHandling()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, (context, _) => context.Response.WriteAsJsonAsync(new
        {
            id = Guid.NewGuid().ToString(),
            responseBody = new { classification = "Technical", confidence = 0.9, draftReply = "Unrelated draft", status = "ReadyForReview" }
        }));

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Null(completed.DraftReply);
        Assert.Equal(1, completed.AttemptCount);
    }

    [Fact]
    public async Task ProcessJob_RedeliveredAfterLastAttempt_DoesNotCallAiAgain()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString,
            (context, _) => Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted), maxAttempts: 1);
        var ticket = await CreateTicketAsync(host);
        await host.AiCalls.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(1, (await host.ReadJobAsync(ticket.JobId)).AttemptCount);

        await host.StopWorkerAsync();
        await host.StartWorkerAsync();

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(1, completed.AttemptCount);
        Assert.Equal(1, host.CallCount);
        Assert.Equal("AI attempt limit reached", completed.ErrorReason);
    }

    [Fact]
    public async Task ProcessJob_WithTemporaryServerError_RetriesThenProducesDraft()
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, attempt) =>
        {
            if (attempt == 1)
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            else
                await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
        });

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ReadyForReview);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.NotNull(completed.DraftReply);
        Assert.Null(completed.ErrorReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket(bool recovers)
    {
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, attempt) =>
        {
            if (recovers && attempt > 1)
            {
                await TicketFlowTestHost.WriteSuccessAsync(context, attempt);
                return;
            }

            context.Response.ContentType = "application/json";
            context.Response.ContentLength = 1024;
            await context.Response.WriteAsync("{\"id\":");
            await context.Response.Body.FlushAsync();
            context.Abort();
        }, maxAttempts: 2);

        var ticket = await CreateTicketAsync(host);

        var expectedStatus = recovers ? AiJobStatus.ReadyForReview : AiJobStatus.ManualHandling;
        var completed = await host.WaitForStatusAsync(ticket.TicketId, expectedStatus);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal("Please help me access my account.", completed.Message);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.Equal(recovers ? null : "AI unavailable", completed.ErrorReason);
        Assert.Equal(recovers ? "Draft for human review" : null, completed.DraftReply);
        Assert.NotNull((await host.ReadJobAsync(ticket.JobId)).CompletedAt);
    }

    [Fact]
    public async Task ProcessJob_WhenAiQuotaRemainsExhausted_WaitsThenUsesManualHandling()
    {
        var attemptTimes = new System.Collections.Concurrent.ConcurrentQueue<long>();
        await using var host = new TicketFlowTestHost();
        await host.StartAsync(rabbit.ConnectionString, async (context, _) =>
        {
            attemptTimes.Enqueue(Stopwatch.GetTimestamp());
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = "1";
            await context.Response.WriteAsJsonAsync(new
            {
                error = new { code = "insufficient_quota", message = "Daily AI token quota exhausted" }
            });
        }, maxAttempts: 2);

        var ticket = await CreateTicketAsync(host);

        var completed = await host.WaitForStatusAsync(ticket.TicketId, AiJobStatus.ManualHandling);
        Assert.Equal(ticket.JobId, completed.JobId);
        Assert.Equal("Please help me access my account.", completed.Message);
        Assert.Equal(2, completed.AttemptCount);
        Assert.Equal(2, host.CallCount);
        Assert.Equal("AI rate limit", completed.ErrorReason);
        Assert.Null(completed.DraftReply);
        var timestamps = attemptTimes.ToArray();
        Assert.Equal(2, timestamps.Length);
        Assert.True(Stopwatch.GetElapsedTime(timestamps[0], timestamps[1]) >= TimeSpan.FromSeconds(1));
        var storedJob = await host.ReadJobAsync(ticket.JobId);
        Assert.NotNull(storedJob.CompletedAt);
        Assert.Null(storedJob.NextAttemptAt);
    }

    private static async Task<TicketCreatedResponse> CreateTicketAsync(TicketFlowTestHost host)
    {
        using var response = await host.Client.PostAsJsonAsync("/api/tickets", new CreateTicketRequest
        {
            UserId = "flow-test-user", Message = "Please help me access my account."
        }).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<TicketCreatedResponse>(Json);
        Assert.NotNull(ticket);
        return ticket;
    }
}