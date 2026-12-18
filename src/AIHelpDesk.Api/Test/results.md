✅ PASSED: StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal_Synchronous(identicalPayload: False) (1384.4783ms)

✅ PASSED: StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal(identicalPayload: True) (634.6958ms)
##

✅ PASSED: StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal_Synchronous(identicalPayload: True) (137.0875ms)

✅ PASSED: StoreTicket_WithDuplicateId_RejectsDuplicateAndPreservesOriginal(identicalPayload: False) (46.5922ms)
##

✅ PASSED: CreateTicket_WithLongMultiIssueDescription_PreservesCompleteMessage_Synchronous (126.9828ms)

✅ PASSED: CreateTicket_WithLongMultiIssueDescription_PreservesCompleteMessage (32.3584ms)
##

✅ PASSED: CreateTicket_WithoutUserId_ReturnsBadRequest_Synchronous (92.9944ms)

✅ PASSED: CreateTicket_WithoutUserId_ReturnsBadRequest (8.7261ms)
##

✅ PASSED: CreateTicket_WithMaximumLengthMessage_ReturnsTicketId_Synchronous (74.2352ms)

✅ PASSED: CreateTicket_WithMaximumLengthMessage_ReturnsTicketId (39.2809ms)
##

✅ PASSED: CreateTicket_WithTenConcurrentUsers_ReturnsUniqueRetrievableTickets_Synchronous (878.958ms)

✅ PASSED: CreateTicket_WithTenConcurrentUsers_ReturnsUniqueRetrievableTickets (1301.5266ms)
##

✅ PASSED: ProcessJob_WithTemporaryServerError_RetriesThenProducesDraft_Synchronous (386.212ms)

✅ PASSED: ProcessJob_WithTemporaryServerError_RetriesThenProducesDraft (504.4568ms)
##

✅ PASSED: ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket(recovers: True) (295.3351ms)

✅ PASSED: ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket(recovers: False) (319.0498ms)

✅ PASSED: ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket_Synchronous(recovers: True) (338.1918ms)

✅ PASSED: ProcessJob_WhenAiConnectionDrops_RetriesWithoutLosingTicket_Synchronous(recovers: False) (314.4005ms)

##

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling_Synchronous(body: "not-json") (183.3553ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling_Synchronous(body: "") (308.4697ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling_Synchronous(body: "{\"responseBody\":{}}") (283.2103ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling_Synchronous(body: "{}") (332.7388ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(body: "not-json") (187.5785ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(body: "{\"responseBody\":{}}") (297.3396ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(body: "{}") (306.2405ms)

✅ PASSED: ProcessJob_WithEmptyOrInvalidResponse_PreservesTicketForManualHandling(body: "") (306.8108ms)
##

✅ PASSED: ProcessJob_WithResponseForAnotherTicket_UsesManualHandling (171.3793ms)

✅ PASSED: ProcessJob_WithResponseForAnotherTicket_UsesManualHandling_Synchronous (191.0919ms)
##

✅ PASSED: ProcessJob_WithTimeout_StopsAtMaxAttemptsAndPreservesTicket (862.0758ms)

✅ PASSED: ProcessJob_WithTimeout_StopsAtMaxAttemptsAndPreservesTicket_Synchronous (904.2894ms)
##

✅ PASSED: ProcessJob_AfterWorkerRestart_RedeliversWithPersistedAttemptCount (305.7308ms)

✅ PASSED: ProcessJob_AfterWorkerRestart_RedeliversWithPersistedAttemptCount_Synchronous (351.748ms)
##

✅ PASSED: CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes (191.3717ms)
Ticket receipt: 62,6 ms; AI response still held.
Final status: 102,6 ms from POST (includes test-controlled hold).

✅ PASSED: CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes_Synchronous (212.0526ms)
Ticket receipt: 65,4 ms; AI response still held.
Final status: 112,8 ms from POST (includes test-controlled hold).
##

✅ PASSED: ProcessJob_WithPersistentServerError_StopsAtMaxAttempts_Synchronous (531.4049ms)

✅ PASSED: ProcessJob_WithPersistentServerError_StopsAtMaxAttempts (396.5612ms)
##

✅ PASSED: ProcessJob_RedeliveredAfterLastAttempt_DoesNotCallAiAgain_Synchronous (326.9364ms)

✅ PASSED: ProcessJob_RedeliveredAfterLastAttempt_DoesNotCallAiAgain (217.7554ms)
##

✅ PASSED: ProcessJob_WhenAiQuotaRemainsExhausted_WaitsThenUsesManualHandling_Synchronous (1196.6518ms)

✅ PASSED: ProcessJob_WhenAiQuotaRemainsExhausted_WaitsThenUsesManualHandling (1511.3643ms)
##

✅ PASSED: CreateTicket_PublishesToRabbitMq_AndWorkerReceivesSameTicket (213.565ms)

✅ PASSED: CreateTicket_PublishesToRabbitMq_AndWorkerReceivesSameTicket_Synchronous (228.6578ms)
##

✅ PASSED: ProcessJob_WithRateLimit_WaitsForRetryAfterThenSucceeds (1296.1376ms)

✅ PASSED: ProcessJob_WithRateLimit_WaitsForRetryAfterThenSucceeds_Synchronous (1294.9582ms)
##

✅ PASSED: TenConcurrentTickets_EachReceivesItsOwnAiResult_Synchronous (2532.8259ms)

✅ PASSED: TenConcurrentTickets_EachReceivesItsOwnAiResult (2716.9716ms)
## 

[CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes] Ticket receipt: 62,6 ms; AI response still held.
Final status: 102,6 ms from POST (includes test-controlled hold).

[CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes_Synchronous] Ticket receipt: 65,4 ms; AI response still held.
Final status: 112,8 ms from POST (includes test-controlled hold).

##
Test Run Summary