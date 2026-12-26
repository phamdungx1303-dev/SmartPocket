# SmartPocket

SmartPocket is a personal finance management web application for students, built with ASP.NET Core MVC, Entity Framework Core and SQLite using the Scrum framework.

## Sprint 1 foundation (S1-01, S1-02)

The current implementation is an ASP.NET Core MVC application shell with the EF Core SQLite database foundation (`ApplicationDbContext`, connection string configuration, initial migration, and isolated SQLite test helpers). Authentication (Identity), categories and transactions are separate planned tasks. The `/health` endpoint is a liveness check only; it does not verify database readiness.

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

## Database & EF Core migrations (S1-02)

The repository pins a local `dotnet-ef` tool (`10.0.16`) via the tool manifest. Restore it once and apply migrations with:

```sh
dotnet tool restore
dotnet ef database update --project src/SmartPocket.Web/SmartPocket.Web.csproj --startup-project src/SmartPocket.Web/SmartPocket.Web.csproj
```

The default connection string is configured via `ConnectionStrings:DefaultConnection` in `src/SmartPocket.Web/appsettings.json` (`Data Source=App_Data/smartpocket.db`). Container runs override this via the `ConnectionStrings__DefaultConnection` environment variable. Local SQLite files under `App_Data/` and `*.db`/`*.sqlite*` journals are ignored by Git — never commit real databases or secrets.

## Project structure

- `src/SmartPocket.Web/`: ASP.NET Core MVC, shared Razor layout (locally bundled Bootstrap grid CSS), `Data/` (`ApplicationDbContext` and DI extensions), and `Migrations/`.
- `tests/SmartPocket.Tests/`: xUnit unit tests and isolated SQLite integration tests (`Data/`).
- `.github/workflows/ci-cd.yml`: automated restore, build, test and release packaging; see [CI/CD and Scrum workflow](docs/ci-cd.md).

## Git workflow

Develop on a feature or chore branch from `develop`; open a pull request and request review before merging. Merge accepted increments to `main` after CI and Definition of Done are satisfied. Do not commit secrets or real personal finance data.

