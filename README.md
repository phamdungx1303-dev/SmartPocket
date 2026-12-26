# SmartPocket

SmartPocket is a personal finance management web application for students, built with ASP.NET Core MVC, Entity Framework Core and SQLite using the Scrum framework.

## Sprint 1 foundation (S1-01, S1-02, S1-03)

SmartPocket uses ASP.NET Core MVC, EF Core SQLite and ASP.NET Core Identity. The `/health` endpoint checks application liveness.

## Prerequisites

- .NET 10 SDK
- Git

## Run locally

```sh
dotnet restore SmartPocket.slnx
dotnet build SmartPocket.slnx --configuration Release --no-restore
dotnet test SmartPocket.slnx --configuration Release --no-build --no-restore
dotnet tool restore
dotnet ef database update --project src/SmartPocket.Web/SmartPocket.Web.csproj --startup-project src/SmartPocket.Web/SmartPocket.Web.csproj
dotnet run --project src/SmartPocket.Web/SmartPocket.Web.csproj
```

Open the HTTP/HTTPS address printed by the application. `/` opens the home page; `/health` returns HTTP 200 and a JSON liveness response. Use the development certificate only for local HTTPS. If needed, use the HTTP launch profile for local testing.

## Database & EF Core migrations (S1-02, S1-03)

The repository pins a local `dotnet-ef` tool (`10.0.16`) via the tool manifest. Restore it once and apply migrations with:

```sh
dotnet tool restore
dotnet ef database update --project src/SmartPocket.Web/SmartPocket.Web.csproj --startup-project src/SmartPocket.Web/SmartPocket.Web.csproj
```

The default connection string is configured via `ConnectionStrings:DefaultConnection` in `src/SmartPocket.Web/appsettings.json` (`Data Source=App_Data/smartpocket.db`). Container runs override this via the `ConnectionStrings__DefaultConnection` environment variable. Local SQLite files under `App_Data/` and `*.db`/`*.sqlite*` journals are ignored by Git — never commit real databases or secrets.

Apply the migrations before registering an account. `AddIdentity` follows `InitialCreate` and creates the Identity tables. Check the target connection and back up existing data before upgrading. Rolling back to `InitialCreate` drops the Identity tables and accounts. Restore a verified backup for databases with existing accounts.

Open `/Account/Register` to create a test account and `/Account/Login` to sign in. See the [two-account test guide](docs/runbooks/S1-03-authentication.md).

## Project structure

After applying migrations, sign in, create an expense category under `/Categories` and open `/Transactions/CreateExpense`. Enter VND as `45000` or `45.000`. See [US01](docs/specs/US01-expense.md) for verification steps.

The `AddTransactions` migration follows `AddCategories` and rebuilds the SQLite category table to add a composite key. Back up the database before upgrading. Rolling back to `AddCategories` removes all transactions.

- `src/SmartPocket.Web/`: ASP.NET Core MVC, shared Razor layout (locally bundled Bootstrap grid CSS), `Data/` (`ApplicationDbContext` and DI extensions), and `Migrations/`.
- `tests/SmartPocket.Tests/`: xUnit unit tests and isolated SQLite integration tests (`Data/`).
- `.github/workflows/ci-cd.yml`: automated restore, build, test and release packaging; see [CI/CD and Scrum workflow](docs/ci-cd.md).

## Git workflow

Develop on a feature or chore branch from `develop`; open a pull request and request review before merging. Merge accepted increments to `main` after CI and Definition of Done are satisfied. Do not commit secrets or real personal finance data.

