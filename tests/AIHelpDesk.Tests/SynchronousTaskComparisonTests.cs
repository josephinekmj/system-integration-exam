using Xunit.Abstractions;

namespace AIHelpDesk.Tests;

public sealed class SynchronousTicketApiTests
{
    [Fact]
    public void CreateTicket_WithoutUserId_ReturnsBadRequest_Synchronous()
    {
        Run(api => api.CreateTicket_WithoutUserId_ReturnsBadRequest());
    }

    [Fact]
    public void CreateTicket_WithMaximumLengthMessage_ReturnsTicketId_Synchronous()
    {
        Run(api => api.CreateTicket_WithMaximumLengthMessage_ReturnsTicketId());
    }

    [Fact]
    public void CreateTicket_WithLongMultiIssueDescription_PreservesCompleteMessage_Synchronous()
    {
        Run(api => api.CreateTicket_WithLongMultiIssueDescription_PreservesCompleteMessage());
    }

    [Fact]
    public void CreateTicket_WithTenConcurrentUsers_ReturnsUniqueRetrievableTickets_Synchronous()
    {
        Run(api => api.CreateTicket_WithTenConcurrentUsers_ReturnsUniqueRetrievableTickets());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal_Synchronous(bool identicalPayload)
    {
        Run(api => api.StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal(identicalPayload));
    }

    private static void Run(Func<TicketApiTests, Task> test)
    {
        var api = new TicketApiTests();
        api.InitializeAsync().GetAwaiter().GetResult();
        try
        {
            test(api).GetAwaiter().GetResult();
        }
        finally
        {
            api.DisposeAsync().GetAwaiter().GetResult();
        }
    }
}

public sealed class SynchronousTicketFlowTests(RabbitMqFixture rabbit, ITestOutputHelper output)
    : IClassFixture<RabbitMqFixture>
{
    [Fact]
    public void CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes_Synchronous()
    {
        Run(flow => flow.CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes());
    }

    [Fact]
    public void CreateTicket_PublishesToRabbitMq_AndWorkerReceivesSameTicket_Synchronous()
    {
        Run(flow => flow.CreateTicket_PublishesToRabbitMq_AndWorkerReceivesSameTicket());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("{}")]
    [InlineData("{\"responseBody\":{}}")]
    public void ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling_Synchronous(string body)
    {
        Run(flow => flow.ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(body));
    }

    [Fact]
    public void ProcessJob_WithTimeout_StopsAtMaxAttemptsAndPreservesTicket_Synchronous()
    {
        Run(flow => flow.ProcessJob_WithTimeout_StopsAtMaxAttemptsAndPreservesTicket());
    }

      [Fact]
    public void TenConcurrentTickets_EachReceivesItsOwnAiResult_Synchronous()
    {
        Run(flow => flow.TenConcurrentTickets_EachReceivesItsOwnAiResult());
    }

    [Fact]
    public void ProcessJob_WithPersistentServerError_StopsAtMaxAttempts_Synchronous()
    {
        Run(flow => flow.ProcessJob_WithPersistentServerError_StopsAtMaxAttempts());
    }

    [Fact]
    public void ProcessJob_WithRateLimit_WaitsForRetryAfterThenSucceeds_Synchronous()
    {
        Run(flow => flow.ProcessJob_WithRateLimit_WaitsForRetryAfterThenSucceeds());
    }

    [Fact]
    public void ProcessJob_AfterWorkerRestart_RedeliversWithPersistedAttemptCount_Synchronous()
    {
        Run(flow => flow.ProcessJob_AfterWorkerRestart_RedeliversWithPersistedAttemptCount());
    }

    [Fact]
    public void ProcessJob_WithResponseForAnotherTicket_UsesManualHandling_Synchronous()
    {
        Run(flow => flow.ProcessJob_WithResponseForAnotherTicket_UsesManualHandling());
    }

    [Fact]
    public void ProcessJob_RedeliveredAfterLastAttempt_DoesNotCallAiAgain_Synchronous()
    {
        Run(flow => flow.ProcessJob_RedeliveredAfterLastAttempt_DoesNotCallAiAgain());
    }

    [Fact]
    public void ProcessJob_WithTemporaryServerError_RetriesThenProducesDraft_Synchronous()
    {
        Run(flow => flow.ProcessJob_WithTemporaryServerError_RetriesThenProducesDraft());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket_Synchronous(bool recovers)
    {
        Run(flow => flow.ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket(recovers));
    }

    [Fact]
    public void ProcessJob_WhenAiQuotaRemainsExhausted_WaitsThenUsesManualHandling_Synchronous()
    {
        Run(flow => flow.ProcessJob_WhenAiQuotaRemainsExhausted_WaitsThenUsesManualHandling());
    }

    private void Run(Func<TicketFlowTests, Task> test)
    {
        test(new TicketFlowTests(rabbit, output)).GetAwaiter().GetResult();
    }
}
