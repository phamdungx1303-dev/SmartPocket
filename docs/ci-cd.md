# SmartPocket CI/CD

## Workflow

The workflow is `.github/workflows/ci-cd.yml`. It runs on pushes to `main` and `develop`, pull requests targeting these branches, version tags starting with `v`, and manual runs from GitHub Actions.

| Stage | Action | Evidence |
| --- | --- | --- |
| Project discovery | Locate one ASP.NET Core MVC Web SDK project and one or more test projects | Discovery log |
| CI | Restore NuGet packages; build in Release; run automated tests | Build/test logs and TRX artifact |
| Delivery | After successful CI on main or a version tag, publish the application | Downloadable release artifact |

SmartPocket now contains the .NET 10 ASP.NET Core MVC application and xUnit test project. The initial workflow failed during discovery before the application existed (run #1); subsequent runs validate real source and tests. CI requires at least one executed test, publishes a temporary application for HTTP smoke tests, and captures TRX, smoke logs, health JSON and home HTML.

## Recommended repository structure

```
SmartPocket/
  .github/workflows/ci-cd.yml
  docs/ci-cd.md
  SmartPocket.slnx
  src/SmartPocket.Web/SmartPocket.Web.csproj
  tests/SmartPocket.Tests/SmartPocket.Tests.csproj
```

Project discovery is not tied to these suggested folder names. Use Microsoft.NET.Sdk.Web for the application and Microsoft.NET.Test.Sdk for the test project. Commit the solution and tests together. The current target framework is .NET 10. EF Core and SQLite are planned for S1-02.

## Scrum workflow

1. The `develop` integration branch is established; create work branches from it.
2. Create a feature branch such as `feature/US01-expense` from develop.
3. Make focused commits referencing the user story and task.
4. Open a pull request into develop; review and wait for successful CI.
5. At Sprint Review, merge accepted increments into main after review.
6. Download the TRX results and publish artifact in Actions; record links in the Project Plan Evidence sheet.
7. Use version tags (such as v1.0.0 after MVP acceptance) only when the Definition of Done is met.

## Deployment

The configured CD stage is continuous delivery of an application package, not deployment to a live server. Hosting has not been selected. To add automatic deployment, confirm the hosting provider, target environment and authentication method. Use GitHub environment secrets; never store credentials, personal transaction data or production SQLite files in the repository. Before deployment, configure persistent SQLite storage, database backup, migration/rollback and smoke tests.

Collect real run links and test evidence. Do not mark a Sprint or release complete based on workflow configuration alone.


## S1-04 / T004 validation record — 2026-12-24

Issue: [#4](https://github.com/phamdungx1303-dev/SmartPocket/issues/4). The checks below ran against real source on GitHub-hosted runners.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Pull request, tests passing | CI success; 3 passed, 0 failed; smoke success | [Run #3](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51561579049) |
| Push to main, normal tests | CI success; 3 passed, 0 failed. CD success; release package uploaded | [Run #6](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51562759609), [TRX/smoke](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51562759609/artifacts/17758311326), [release](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51562759609/artifacts/17757264712) |
| Isolated push, intentionally failing unit test | Restore/build success; 3 passed, 1 intentionally failed. CI failure; CD skipped. TRX uploaded; no release artifact | [Run #7](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51563968853), [CI job](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51563968853/job/159365808502), [skipped CD](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51563968853/job/159366325391), [failed-test TRX](https://github.com/phamdungx1303-dev/SmartPocket/actions/runs/51563968853/artifacts/17759316007) |

### Controlled failure procedure

- Forked an isolated branch `chore/S1-04-validate-ci-cd` from develop; no commit was pushed to main or develop.
- [Probe commit](https://github.com/phamdungx1303-dev/SmartPocket/commit/c81b04b7e60e523e769cbcc36fe2fc5c17e0a3b8) adds one deliberately failing xUnit assertion. Only on the isolated branch, the push trigger and delivery eligibility condition were extended to that branch; `needs: ci` and the CI/test steps were unchanged. This makes delivery eligible by ref, so its skipped result demonstrates the failed prerequisite rather than the normal PR/branch condition alone.
- After the evidence was captured, [cleanup commit](https://github.com/phamdungx1303-dev/SmartPocket/commit/7f460d16ced95ed877b0158c47aec2353720b360) restored the original tree exactly; the intentional test and temporary eligibility rule were removed. Do not merge the probe branch. The production workflow retains main/version-tag delivery eligibility only.
- Artifact retention is 14 days. Archive the evidence before expiry. Review and PO acceptance must be recorded separately; the CI/CD evidence is not a complete Sprint 1 release or a server deployment.
