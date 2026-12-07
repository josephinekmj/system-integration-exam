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

- `SystemIntegrationExam.slnx`: solution containing one web project.
- `src/SystemIntegrationExam.Api`: minimal ASP.NET Core host targeting `net10.0`.
- `global.json`: .NET SDK selection.

No AI integration, background jobs, database, or exam-specific behavior is included.