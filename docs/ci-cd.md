# SmartPocket CI/CD

## Workflow

The workflow is `.github/workflows/ci-cd.yml`. It runs on pushes to `main` and `develop`, pull requests targeting these branches, version tags starting with `v`, and manual runs from GitHub Actions.

| Stage | Action | Evidence |
| --- | --- | --- |
| Project discovery | Locate one ASP.NET Core MVC Web SDK project and one or more test projects | Discovery log |
| CI | Restore NuGet packages; build in Release; run automated tests | Build/test logs and TRX artifact |
| Delivery | After successful CI on main or a version tag, publish the application | Downloadable release artifact |

The repository currently contains no application project. The initial workflow is expected to fail during discovery; this is not a build or test failure in an existing application. Once the real source and tests are committed, the same workflow runs automatically. CI requires at least one executed test.

## Recommended repository structure

```
SmartPocket/
  .github/workflows/ci-cd.yml
  docs/ci-cd.md
  SmartPocket.sln
  src/SmartPocket.Web/SmartPocket.Web.csproj
  tests/SmartPocket.Tests/SmartPocket.Tests.csproj
```

Project discovery is not tied to these suggested folder names. Use Microsoft.NET.Sdk.Web for the application and Microsoft.NET.Test.Sdk for the test project. Commit the solution and tests together. The planning stack is ASP.NET Core MVC, EF Core, SQLite, and .NET 10; finalize the SDK with the team.

## Scrum workflow

1. Create `develop` from `main` when ready.
2. Create a feature branch such as `feature/US01-expense` from develop.
3. Make focused commits referencing the user story and task.
4. Open a pull request into develop; review and wait for successful CI.
5. At Sprint Review, merge accepted increments into main after review.
6. Download the TRX results and publish artifact in Actions; record links in the Project Plan Evidence sheet.
7. Use version tags (such as v1.0.0 after MVP acceptance) only when the Definition of Done is met.

## Deployment

The configured CD stage is continuous delivery of an application package, not deployment to a live server. Hosting has not been selected. To add automatic deployment, confirm the hosting provider, target environment and authentication method. Use GitHub environment secrets; never store credentials, personal transaction data or production SQLite files in the repository. Before deployment, configure persistent SQLite storage, database backup, migration/rollback and smoke tests.

Collect real run links and test evidence. Do not mark a Sprint or release complete based on workflow configuration alone.
