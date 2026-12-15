# System Integration Exam

Empty C# / ASP.NET Core workspace targeting .NET 10 LTS.
The exam functionality is not implemented.

## Prerequisites

- .NET 10 SDK (10.0.112 or a newer stable .NET 10 SDK, as configured in global.json)
- VS Code with the C# Dev Kit extension recommended

## Build

Run from the repository root:

```bash
dotnet build SystemIntegrationExam.slnx
```

## Run

```bash
dotnet run --project src/SystemIntegrationExam.Api --no-launch-profile --urls http://127.0.0.1:5080
```

The application has no endpoints. HTTP 404 at `/` is expected.
Stop the application with Ctrl+C.

## Structure

- `SystemIntegrationExam.slnx`: solution containing the runnable API and test projects.
- `src/AIHelpDesk.Api/`: runnable ASP.NET Core API project targeting `net10.0`.
- `global.json`: .NET SDK selection.
- `tests/AIHelpDesk.Tests/`: shared xUnit test project.

No AI integration, background jobs, database, or exam-specific behavior is included.

## Tests

Run the xUnit setup smoke test from the repository root:

```bash
dotnet test tests/AIHelpDesk.Tests/AIHelpDesk.Tests.csproj
```

`TestSetupSmokeTests` only proves that xUnit discovers and runs a test. It does not test the helpdesk flow.

## #26: Sagskvittering før AI-svar

**Planlagt, ikke kørt**

- **Arrange:** Opret en gyldig ticket-request, og forbered et AI-svar, som testen kan holde tilbage og frigive. Brug kun ruten og requesttypen ved navn, når de er defineret af API-kontrakten.
- **Act:** Når det rigtige POST-endpoint er klar, send ticket-requesten til det. Hold AI-svaret tilbage, mens HTTP-kvitteringen verificeres.
- **Assert:** API’et skal returnere en kvittering med sagsnummer, før AI-svaret frigives. En øvre ventetid må kun fungere som sikkerhedsnet mod en hængende test og må ikke påstå en bestemt millisekundgrænse som et produktkrav.
- **Oprydning:** Frigiv AI-svaret i `finally`, også når testen fejler. Først derefter må testen verificere AI-jobbets slutstatus, når API’et har en eksisterende og pålidelig måde at observere den. Timeout er et separat scenarie og er ikke en forudsætning for denne test.

Der er endnu ingen verificeret AI-kontrakt eller interface, som en kontrolleret testdouble kan implementere. Der er heller ikke noget kørligt ticket-POST-endpoint eller jobstatus-endpoint. Derfor er der ingen testdouble og ingen #26-test implementeret i denne omgang.