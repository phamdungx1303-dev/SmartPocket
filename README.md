# SmartPocket

SmartPocket is a personal finance management web application for students, built with ASP.NET Core MVC, Entity Framework Core and SQLite using the Scrum framework.

## Sprint 1 bootstrap (S1-01)

The current implementation is an ASP.NET Core MVC application shell and automated test project. Authentication, EF Core/SQLite, categories and transactions are separate planned tasks. The `/health` endpoint is a liveness check only; it does not verify database readiness.

## Prerequisites

- .NET 10 SDK
- Git

## Run locally

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx --configuration Release --no-restore
dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore
dotnet run --project src/SmartPocket.Web/SmartPocket.Web.csproj
```

Open the HTTP/HTTPS address printed by the application. `/` opens the home page; `/health` returns HTTP 200 and a JSON liveness response. Use the development certificate only for local HTTPS. If needed, use the HTTP launch profile for local testing.

## Project structure

- `src/SmartPocket.Web/`: ASP.NET Core MVC and shared Razor layout, using locally bundled Bootstrap grid CSS.
- `tests/SmartPocket.Tests/`: xUnit tests for the home view, liveness response and error request identifier.
- `.github/workflows/ci-cd.yml`: automated restore, build, test and release packaging; see [CI/CD and Scrum workflow](docs/ci-cd.md).

## Git workflow

Develop on a feature or chore branch from `develop`; open a pull request and request review before merging. Merge accepted increments to `main` after CI and Definition of Done are satisfied. Do not commit secrets or real personal finance data.

