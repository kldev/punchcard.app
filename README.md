<div align="center">

# Punchcard

**People record hours on projects.**
Employees fill in a week of hours per project, send the month, and their manager accepts or returns it.
Today the base is in place: accounts, roles, sessions, sign-in with lockout and a full audit; hours come next.

![.NET 11](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white)
![SQL Server](https://img.shields.io/badge/SQL%20Server-azure--sql--db--server-CC2927?logo=microsoftsqlserver&logoColor=white)
![Liquibase 5](https://img.shields.io/badge/Liquibase-5.0-2962FF?logo=liquibase&logoColor=white)
![Aspire 17](https://img.shields.io/badge/Aspire-17-512BD4?logo=dotnet&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)

</div>

---

## Why it is interesting

- **The logic lives in the database.** Every write is a stored procedure, every read a view or table function in
  schema `app`. The API adds only what a database cannot do: hashing passwords with BCrypt and checking password rules.
- **One contract for every refusal.** A procedure takes `@user_id` and returns `@problems` (a JSON list of
  `{number, pointer, detail}`) or `THROW`s; the number range decides the HTTP status (51xxx 400, 513xx 403, 514xx 404,
  519xx 409). Every number is registered in [`db/errors.md`](db/errors.md).
- **Everything is audited.** A generated trigger writes whole rows of every change to `audit.change_log`; every
  procedure call goes to `audit.call_log` (without passwords or hashes) and every sign-in attempt to
  `audit.sign_in_log`. The accounts table has its own trigger, so signing in does not flood the audit.
- **Sessions in the database.** The cookie holds a random key, the database only its SHA-256; roles are read on every
  request, so a change of roles works from the next request. Five wrong passwords lock signing in for 15 minutes,
  with the same answer as a wrong password.
- **Rules that need a lock have one.** The last active owner cannot lose the role, even when two owners take it from
  each other at the same moment (`UPDLOCK, HOLDLOCK` in `app.account_role_remove`).
- **Tested against the real database.** 69 tests (104 cases with theories) run over HTTP and at procedure level on
  SQL Server in Testcontainers, built by the same Liquibase changelog as every other environment.
- **Measured.** A k6 test with 100 ramping users and 5 administrators creating accounts: 0% failed requests, p95 under
  3 ms for reads and about 110 ms for signing in (BCrypt).

## Architecture

```mermaid
flowchart TB
    user["🧑‍💼 Employee · Manager · Owner"]

    subgraph api["Punchcard.Api · ASP.NET Core · https 7219"]
        endpoints["Endpoints<br/>IEndpointGroup · RequireSignedIn · RequireRole"]
        mediator["Mediator<br/>LoggingBehavior · TransactionBehavior"]
        write["Commands<br/>DbSession → stored procedures"]
        read["Queries<br/>EF Core read-only → views"]
    end

    subgraph db["SQL Server · database punchcard"]
        app[("schema app<br/>accounts · roles · sessions<br/>procedures · views")]
        audit[("schema audit<br/>change_log · call_log · sign_in_log")]
    end

    liquibase["Liquibase<br/>db/changelog"]

    user -->|"cookie punchcard.session"| endpoints
    endpoints --> mediator
    mediator --> write
    mediator --> read
    write -->|"BEGIN · EXEC app.* · COMMIT"| app
    read -->|"SELECT FROM app.*"| app
    app -->|"triggers · log procedures"| audit
    liquibase -->|"migrate"| db

    classDef proc fill:#eef4ff,stroke:#1e4f91,color:#0b1f3a
    class endpoints,mediator,write,read,liquibase proc
```

Each feature is one file in `src/Punchcard.Api/Features/<Area>/` with its request, handler and endpoint. A write
procedure is described once as a record (`IProcedure<T>`); `DbSession` adds the signed-in person and turns refusals
into `RefusedException`, which becomes ProblemDetails.

### One request

```mermaid
sequenceDiagram
    autonumber
    actor Owner
    participant Api as Punchcard.Api
    participant Db as SQL Server
    Owner->>Api: PUT /api/accounts/42/roles/manager
    Api->>Db: EXEC app.session_check
    Db-->>Api: account and its roles
    Api->>Api: RequireRole owner
    Api->>Db: BEGIN · EXEC app.account_role_add with user_id
    alt refused
        Db-->>Api: THROW 51303 own roles
        Api-->>Owner: 403 ProblemDetails with problems
    else done
        Db-->>Api: added · audit row written by the trigger
        Api->>Db: COMMIT
        Api-->>Owner: 204
    end
```

## Stack

| Area | Choice |
|---|---|
| API | ASP.NET Core on .NET 11, minimal APIs in vertical slices, Mediator 3 (source generated) |
| Database | SQL Server (`mcr.microsoft.com/mssql/azure-sql-db-server`), stored procedures, views, table functions |
| Data access | Dapper for procedures, EF Core 11 read-only for views |
| Migrations | Liquibase 5, a folder per module, one object per file; routines with `runOnChange` |
| Security | session cookie with SHA-256 in the database, BCrypt, roles employee · manager · owner |
| API docs | OpenAPI with Scalar at `/docs` (Development) |
| Local run | docker compose, or Aspire 17 AppHost (SQL Server, migrations, seed, API, dashboard) |
| Telemetry | OpenTelemetry (logs, metrics, traces incl. SQL), exported only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set |
| Tests | xUnit v3 on Microsoft.Testing.Platform, Testcontainers, k6 for load |
| Formatting | CSharpier, run on staged files by a Husky.Net pre-commit hook |

## Documentation

| Document | What is in it |
|---|---|
| [docs/domain.md](docs/domain.md) | people, projects, hours: meaning, roles, rules, example data |
| [docs/domain-library.md](docs/domain-library.md) | requirements, rules with their error numbers, enums |
| [docs/recording-hours.md](docs/recording-hours.md) | saving a week, sending a month, deciding about it |
| [docs/hours-sheet.md](docs/hours-sheet.md) | the week sheet component, edited like a spreadsheet |
| [docs/dev/](docs/dev/) | recipes: a write, a read, changing the database, tests |
| [docs/guide/](docs/guide/README.md) | the SQL Server guide: why the logic is in the database, how to add a table, a read or a write, with examples |
| [db/errors.md](db/errors.md) | every error number, its procedure and HTTP status |
| [CLAUDE.md](CLAUDE.md) | commands and architecture in short, for coding agents |

## Run it

Just to look at it, with Docker only: `showcase/run.sh` (or `showcase/run.ps1`) builds and starts the database, the seed
with the demo scenario and the page on http://localhost:8090; `administrator` / `admin512!`, every demo person
`demo512!`. More in [showcase/README.md](showcase/README.md).

To work on it, needs the .NET 11 SDK and Docker.

```bash
./init.sh                 # creates .env with generated passwords (git-ignored)
./start.sh                # SQL Server on localhost:2443, migrations, seed
dotnet run --project src/Punchcard.Api   # https://localhost:7219, Scalar at /docs
```

The page (`web/`, React, Vite and shadcn/ui) with the API on profile http:

```bash
dotnet run --project src/Punchcard.Api -lp http   # API on http://localhost:5176
cd web && corepack enable && yarn install && yarn dev   # http://localhost:5173
```

`yarn build` puts the page into the API's `wwwroot`, so one host serves both (the Docker image does it too). More in
[web/README.md](web/README.md). Which screen needs which endpoints and capability: [docs/frontend.md](docs/frontend.md).

End-to-end tests of the page (Playwright with the installed Chrome) run on a separate stack with its own database and
the demo seed, so the development data stays as it is:

```bash
./e2e.sh                   # project punchcard-e2e: SQL Server on :2444, the API with the page on :8095 (start over)
cd web && yarn e2e         # screenshots to docs/screens
./e2e.sh stop              # stop it, keep the data; ./e2e.sh start brings it back without building
./e2e.sh down              # remove it with its data
```

`./e2e.sh status` and `./e2e.sh logs [service]` show the containers and their logs. In PowerShell: `./e2e.ps1` with the
same commands; both call `web/e2e/stack.sh` and `web/e2e/stack.ps1`.

Or everything in one dashboard with Aspire (no `.env` needed, passwords are generated by Aspire):

```bash
./start.sh aspire
```

The seed creates `administrator` (owner, password from `.env` or the Aspire parameter `admin-password`) and the demo
data of the scenario `software-house` (`Seed__Scenario`): a software house of 23 people made up with Bogus, with
projects, assignments and four months of hours and month decisions, every account with the password `demo512!`. The
dates follow today; a second run changes nothing.

Tests and the load test:

```bash
cd tests/Punchcard.Tests && dotnet test      # Docker needed: SQL Server starts in a container
perf/run.sh                                  # k6 against the API in Release (compose database)
perf/run-aspire.sh                           # k6 against the running Aspire stack
```

## Status

Not a production project. Done: accounts, roles, sessions, sign-in lockout, sign-in history, audit, load test.
Next, as described in [docs/domain.md](docs/domain.md): employees, projects, assignments and recording hours.

## License

[MIT](LICENSE) © Punchcard contributors
