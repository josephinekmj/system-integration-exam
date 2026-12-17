# System Integration Exam

ASP.NET Core helpdesk targeting .NET 10 LTS. Tickets are stored in SQL Server;
AI jobs are published through RabbitMQ and processed by a hosted worker in the API process.

The merged team code also contains a separate EasyNetQ worker and completion consumer.
The POST endpoint retains the local `IAiJobPublisher` flow and `helpdesk.ai-jobs` queue,
so the separate worker is not needed for this flow and does not consume that queue.
The completion consumer is registered for the team's EasyNetQ messages. The two transports
are not interchangeable; the tests below verify the API-hosted flow, not the standalone worker.

## Prerequisites

- .NET 10 SDK (10.0.112 or a newer stable .NET 10 SDK, as configured in global.json)
- Docker for RabbitMQ integration tests and local infrastructure
- An initialized SQL Server database for running the application (not required for tests)
- VS Code with the C# Dev Kit extension recommended

## Build

Run from the repository root:

```bash
dotnet build SystemIntegrationExam.slnx
```

## Run

Start the local broker (development credentials only):

```bash
docker compose -f src/AIHelpDesk.Api/dockercompose.yaml up -d rabbitmq
```

Configure `ConnectionStrings:DefaultConnection` for your own initialized development database.
Existing `AiJobs` tables need the nullable retry timestamp column below. Run this only
against that development database, before starting the updated API; existing `Attempts`
values are retained and mapped to the `AttemptCount` property. The application does not
automatically create or migrate SQL Server databases.

```sql
IF COL_LENGTH('dbo.AiJobs', 'NextAttemptAt') IS NULL
	ALTER TABLE dbo.AiJobs ADD NextAttemptAt datetime2 NULL;
```

Run the mock and API in separate terminals:

```bash
dotnet run --project AIMock.Api --no-launch-profile --urls http://localhost:5000
dotnet run --project src/AIHelpDesk.Api --no-launch-profile --urls http://127.0.0.1:5080
```

`POST /api/tickets` accepts `{"userId":"user-1","message":"I need help"}` and returns
HTTP 202 with `ticketId`, `jobId` and a status URL in `Location`, after broker confirmation.
`GET /api/tickets/{ticketId}` returns status, `attemptCount`, category, confidence, draft and error reason.
HTTP 404 at `/` is expected. Stop applications with Ctrl+C.

The `AiProcessing` section in `src/AIHelpDesk.Api/appsettings.json` configures the broker,
queue, AI endpoint, maximum attempts, request timeout and retry delay. Environment variables
such as `AiProcessing__Endpoint` override these values. The doubled `/AIMock/AIMock/Success`
path matches the existing mock controller's route. Replace development credentials outside local development.

## Structure

- `SystemIntegrationExam.slnx`: solution containing the runnable API and test projects.
- `src/AIHelpDesk.Api/`: runnable ASP.NET Core API project targeting `net10.0`.
- `src/AIHelpDesk.Contracts/`: shared ticket, status and queue message contracts.
- `src/AIHelpDesk.Worker/`: team's standalone EasyNetQ worker (not used by the local POST flow).
- `AIMock.Api/`: existing HTTP AI mock.
- `global.json`: .NET SDK selection.
- `tests/AIHelpDesk.Tests/`: shared xUnit test project.

## Processing

The durable queue uses persistent messages, publisher confirmations, manual acknowledgments,
prefetch 1 and one active consumer. The worker saves `AttemptCount` before each HTTP attempt;
the first attempt is 1. HTTP 408/429/5xx, transport failures and timeouts are retried up to
`MaxAttempts`. HTTP 429 honors `Retry-After`, with at least `RetryDelay` between attempts.
`NextAttemptAt` persists the retry deadline across worker restarts. Completed deliveries
are ignored on redelivery. A valid response must match the ticket ID and contain a nonempty
known category in `classification`, a `confidence` between 0 and 1, and a nonempty
`draftReply` with `status=ReadyForReview`, matching the merged AI mock contract.

Valid drafts become `ReadyForReview`. Invalid/empty responses, nontransient HTTP errors
and exhausted retries become `ManualHandling`, retaining the ticket and error reason.
No AI draft is automatically sent to the user.

Limitations: database save and broker publish are not an atomic transaction (no outbox).
A publish failure now retains the team's fallback: mark the stored job `ManualHandling`
with `Queue unavailable` and return a receipt. A failure during this fallback or an uncertain
publish outcome still needs operator reconciliation. Existing queued rows are not
automatically published. Single-consumer processing also means a slow job or retry delay holds
up later AI jobs, but does not make ticket acknowledgment wait for AI. Database behavior is
tested with isolated SQLite, not SQL Server; the SQL upgrade above has not been executed by the tests.

## Tests

Run all tests from the repository root with Docker running:

```bash
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj
```

`TicketApiTests` covers validation, 4000-character input, detailed multi-issue descriptions,
ten concurrent ticket requests and duplicate database IDs, with a recording publisher.
`TicketFlowTests` exercises the real RabbitMQ publisher and worker
against a disposable RabbitMQ container, an isolated SQLite database per scenario and a controlled
HTTP AI stub on a dynamic loopback port. No shared SQL Server or real AI service is used.
Testcontainers removes the broker after the tests; each test removes its database and HTTP host.
The first run downloads the broker image. These tests are not silently skipped when Docker is unavailable.

Run only the flow tests with timing output:

```bash
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj --filter 'FullyQualifiedName~TicketFlowTests' --logger 'console;verbosity=detailed'
```

The synchronous comparison suite runs the same API and RabbitMQ scenarios with void test
methods. It is implemented by `SynchronousTicketApiTests` and
`SynchronousTicketFlowTests`, and uses the same test setup, IDs and assertions as the async
test methods. Run the API comparison cases and flow comparison cases separately:

```bash
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj --filter 'FullyQualifiedName~SynchronousTicketApiTests'
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj --filter 'FullyQualifiedName~SynchronousTicketFlowTests'
```

## Tildelte testopgaver

| Issue | Dækning | Testklasse |
| --- | --- | --- |
| #20 | Ti samtidige brugere får unikke sagsnumre; alle sager kan hentes igen. | `TicketApiTests` |
| #21 | Maksimal tekstlængde og en lang, detaljeret henvendelse om flere problemer bevares uden tab. | `TicketApiTests` |
| #22 | Afbrudt HTTP-forbindelse med og uden genopretning samt vedvarende kvoteudtømning; retries, ventetid og bevaret sag kontrolleres. | `TicketFlowTests` |
| #23 | Manglende bruger-ID giver HTTP 400 med valideringsfejl. | `TicketApiTests` |
| #26 | Sagskvittering før frigivelse af AI-svar; samme sag følges til slutstatus, og tiderne måles særskilt. | `TicketFlowTests` |
| #27 | Samme ticket-ID forsøges gemt igen med både identisk og ændret indhold; primærnøglen afviser dubletten, og oprindelig sag og job bevares. | `TicketApiTests` |

#27 testes ved databasegrænsen med SQLite, fordi API'et selv genererer ticket-ID'er og ikke
modtager dem fra klienten. Der er ikke indført en ny ID-parameter eller HTTP-idempotenskontrakt.
Testen kontrollerer den konkrete primærnøglefejl og at transaktionen ikke efterlader et ekstra job.

I #22 afbryder HTTP-stubben forbindelsen midt i svaret. Kvoteudtømning modelleres som HTTP 429
med `insufficient_quota` i svaret og `Retry-After`; workeren følger sin eksisterende 429-politik.
Dette verificerer fallback ved denne kontrakt, ikke en bestemt ekstern AI-udbyders tokenregnskab.

## #26: Sagskvittering før AI-svar

**Implementeret og kørt lokalt**

`CreateTicket_WhenAiResponseIsPending_ReturnsTicketIdBeforeAiCompletes` holder HTTP-stubbens
AI-svar tilbage, verificerer 202 og sagsnummer, observerer workerens faktiske HTTP-kald for samme
ticket og kontrollerer, at jobbet stadig er `Processing` med ét forsøg. Svaret frigives i `finally`.
Testen følger derefter samme ticket og job til `ReadyForReview` og verificerer udkastet.

Kvitteringstid og tid til slutstatus måles særskilt fra POST-start. Sluttiden inkluderer testens
kontrollerede ventetid og statuspolling. Målingerne er lokale observationer, ikke SLA eller
millisekundkrav; tidsgrænserne beskytter kun mod hængende tests. Der findes ingen synkron
helpdeskvariant i repoet, så der er ikke lavet en synkron/asynkron sammenligning.

En særskilt test kontrollerer, at en besked faktisk ligger i RabbitMQ før workerstart, og at
workeren derefter behandler den til korrekt ticket. Det er ikke nok, at databasen siger `Queued`.
Andre flowtests dækker tomt/ugyldigt svar, forkert ticket-ID, timeout, midlertidig og vedvarende
serverfejl, rate limit med ventetid, genlevering med gemt forsøgstæller og genlevering efter
sidste tilladte forsøg uden endnu et AI-kald.

Oprindeligt testgrundlag: commit `29fe14659a5d21d016eb2884243ada4d86e38792` plus lokale ændringer.
Efter sammenfletning af teamets branches: commit `ae10dd7a8d9f9334362ce2bfbb77a4f8c7a2dda6`
plus lokale, ikke-committede ændringer. Alle 17 tests bestod efter sammenfletningen;
testsættet er siden udvidet til 23 testcases med dækningen ovenfor.
Synopsis og CI er ikke ændret.