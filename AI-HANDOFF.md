# AI Handoff: System Integration Exam

Prepared on 2026-12-17 for Josephine's private AI assistant. This is a project
status document, not an automatically loaded agent configuration.

## Scope and Git Context

- Repository: `josephinekmj/system-integration-exam`.
- Code branch: `setup-tests-issue-8`, not `main`.
- Separate handoff branch: `josephine`, based on code commit `4db36b4`.
  The handoff update on this branch changes documentation only; the original
  handoff is also retained in the code branch's history.
- Latest merged team baseline: `6fab1c0` from `origin/Test/merge-branch`.
- All remote branch tips fetched during the preceding merge were ancestors of
  that baseline. This does not imply that future team commits are included.
- The changes accompanying this document preserve the local API-hosted AI flow,
  incorporate the team code, repair namespace references, and complete the six
  assigned test tasks below.
- The latest merge removed the unused Validation class and corrected the
  incoming standalone worker's TicketCategories reference to TicketCategory.
- Identify the commit containing this handoff with
  `git log -1 --format='%H %s' -- AI-HANDOFF.md`.
- A local backup stash named `backup-before-team-merge-2026-12-17` was retained.
  Stashes are not pushed; do not assume it exists in another checkout.

## Task Status

These are the six GitHub issues assigned to Josephine at the last check.
Their tests are implemented and have passed locally. The GitHub issues were
still open at that check; no issue-closing action has been performed here.

| Issue | Verified coverage |
| --- | --- |
| #20 | Ten concurrent users create ten distinct, retrievable tickets. |
| #21 | A 4000-character message and a detailed multi-issue description are preserved; the complex description is also checked in the publication envelope. |
| #22 | A real HTTP connection is interrupted mid-response, with both recovery and persistent failure tested. Persistent quota exhaustion uses HTTP 429 and Retry-After. Tickets survive failures and retries stop at MaxAttempts. |
| #23 | Missing UserId returns HTTP 400 with a validation error. |
| #26 | POST returns a ticket ID while the AI HTTP response is held behind a test gate. After release, the same ticket/job reaches ReadyForReview. A separate test proves actual broker publication before worker startup and subsequent consumption. |
| #27 | Duplicate ticket IDs with identical and different payloads are rejected by the database primary key. The original ticket/job survive, with no extra job left behind. |

Important boundaries:

- #27 is a persistence-layer test using SQLite. The API generates IDs itself;
  CreateTicketRequest has no client-supplied ID. No HTTP idempotency contract or
  duplicate-ID HTTP endpoint was introduced.
- #22 models exhausted tokens as persistent HTTP 429 with an insufficient_quota
  response body. The processor follows its existing HTTP-status retry policy;
  it does not interpret provider-specific billing or quota semantics.
- These results do not mean every task assigned to the rest of the team is done.

## Active Architecture

1. POST /api/tickets saves SupportTicket and AiJob, then invokes IAiJobPublisher.
2. RabbitMqJobQueue publishes a persistent AiJobRequested to helpdesk.ai-jobs
   and awaits publisher confirmation.
3. AiJobWorker, hosted inside the API, consumes with manual acknowledgment,
   prefetch 1 and a single active consumer.
4. AiJobProcessor loads stored state and calls the configured HTTP AI endpoint.
   AttemptCount is saved before each call, starting at 1. NextAttemptAt retains
   the retry deadline. Terminal jobs are ignored on redelivery.
5. A valid correlated response produces ReadyForReview; invalid output or
   exhausted retries produces ManualHandling. GET /api/tickets/{ticketId}
   exposes the result. Drafts are not automatically sent to end users.

The team also added AIHelpDesk.Worker, a separate EasyNetQ worker, and an
AiJobCompletedConsumer in the API. They remain in the solution. The separate
worker does NOT consume the local helpdesk.ai-jobs queue, and the active POST
flow does not publish via EasyNetQ PubSub. Do not describe the two paths as one
fully integrated or interchangeable transport. The 23 tests verify the
API-hosted path, not an end-to-end run of the separate worker.

The latest team merge adds ExecuteSync, HandleSync and CallAiSync helpers to
the standalone worker. ExecuteAsync still uses HandleAsync; the sync helpers
are not wired into the active POST flow. Their presence does not establish a
working synchronous helpdesk endpoint or a measured sync/async comparison.

The merged AI success response uses a root id matching the ticket ID and a
responseBody containing classification (a known TicketCategory), confidence
between 0 and 1, nonempty draftReply, and status ReadyForReview.

## Key Files

- [README.md](README.md): run commands, configuration, limitations and task coverage.
- [TicketApiTests.cs](tests/AIHelpDesk.Tests/TicketApiTests.cs): API validation, concurrency, long messages and duplicate-ID persistence tests.
- [TicketFlowTests.cs](tests/AIHelpDesk.Tests/TicketFlowTests.cs): real RabbitMQ/HTTP flow, gate, failures, retries and redelivery tests.
- [TicketFlowTestHost.cs](tests/AIHelpDesk.Tests/TicketFlowTestHost.cs): disposable broker fixture, local HTTP stub, isolated database and worker lifecycle.
- [AIHelpDeskController.cs](src/AIHelpDesk.Api/Controllers/AIHelpDeskController.cs): active POST/GET behavior and publication failure fallback.
- [AiJobProcessor.cs](src/AIHelpDesk.Api/Processing/AiJobProcessor.cs): persisted attempt budget, HTTP handling and result validation.
- [AiJobWorker.cs](src/AIHelpDesk.Api/Processing/AiJobWorker.cs): active API-hosted consumer.
- [RabbitMqJobQueue.cs](src/AIHelpDesk.Api/Processing/RabbitMqJobQueue.cs): active publisher and queue declaration.
- [AiProcessingRegistration.cs](src/AIHelpDesk.Api/Processing/AiProcessingRegistration.cs): registration of the active flow.
- [Standalone worker](src/AIHelpDesk.Worker/AiJobWorker.cs): the team's separate EasyNetQ implementation.

## Verification

Last full local run after merging the code now at `4db36b4`:

- 23 tests passed, zero failed, zero skipped.
- The entire solution built successfully.
- No editor diagnostics in the touched test files.
- git diff --check passed.
- The merged Docker Compose configuration passed validation in the preceding work.

Commands from the repository root:

```bash
dotnet build SystemIntegrationExam.slnx --nologo
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj --logger 'console;verbosity=detailed'
git diff --check
docker compose -f src/AIHelpDesk.Api/dockercompose.yaml config --quiet
```

The project uses .NET SDK 10.0.112, xUnit v2 and VSTest. Use the positional
project path shown above. Docker must be running for the flow tests. Tests use
a disposable RabbitMQ container, per-test SQLite files and an HTTP stub on a
dynamic loopback port. They do not use a shared SQL Server or a real AI provider.

An earlier full-run #26 observation was 32.5 ms to the ticket receipt and 70.9 ms
to the observed final status, both measured from POST start. The latter includes
the test-controlled hold and status polling. These are local observations, not
an SLA or a benchmark. These timings predate the latest team merge; the tests
passed again after that merge, but no new timing comparison was recorded.
The new sync helpers have not been compared with the API-hosted flow.

## Known Limitations

- Database save and broker publication are not atomic; there is no outbox.
  Publication failure has a ManualHandling fallback, but uncertain outcomes or
  failure during that fallback still require reconciliation.
- Old queued database rows are not automatically republished.
- A slow job or retry delay holds up later AI jobs in the single-consumer queue.
- NextAttemptAt is not included in the team's existing EF migrations. README
  documents the nullable SQL column addition for an initialized development
  database. It has not been applied to a shared database by this work. Review
  schema and migration state before running against SQL Server.
- SQLite test results do not establish SQL Server integration correctness.
- Development broker configuration is for local use only. Use appropriate
  secret management outside local development; no private credentials belong
  in this handoff.

## Continuing Work

Read the current git status and relevant files before changing anything; the
user and team may have made later edits. Preserve their work. Keep future work
within the user's requested scope. Synopsis and CI have not been changed.
Do not silently migrate the active flow to the standalone worker or claim the
SQL Server upgrade, external AI integration or GitHub issue closure is verified.

If asked to close issues or prepare a review, use the task coverage and caveats
above, and verify the current commit and test results first. GitHub CLI was not
authenticated at the last issue check; public issue data was read without login.
Remote publication must be verified separately: local commits and branches do
not establish that a push succeeded. Push was blocked by repository write
permissions when this handoff branch was prepared.