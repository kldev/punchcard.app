# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Punchcard: people record hours on projects. ASP.NET Core API on .NET 11 (SDK pinned in `global.json`), SQL Server
(the `mcr.microsoft.com/mssql/azure-sql-db-server` image everywhere: compose, Aspire, tests), Liquibase migrations.
Not a production project: the local database may be recreated from scratch at any time.
The domain (roles, rules, error numbers, what comes next) is in `docs/domain.md` and `docs/domain-library.md`: read
them before adding a rule, and use their error numbers.

Recipes, read the one that fits before starting such a task: [a write operation](docs/dev/write-operation.md),
[a read](docs/dev/read-operation.md), [changing the database](docs/dev/database-changes.md), [tests](docs/dev/testing.md).
The [SQL Server guide](docs/guide/README.md) explains them with examples, for a developer new to the repository.

## Commands

```bash
dotnet build Punchcard.slnx

# Tests: xUnit v3 on Microsoft.Testing.Platform; Testcontainers start SQL Server and run Liquibase (Docker needed).
cd tests/Punchcard.Tests
dotnet test                                                         # all
dotnet test -- --filter-class 'Punchcard.Tests.Security.SessionTest' # one class (repeat the option for more)
dotnet test -- --filter-method '*SignInCommandTest.ToString*'      # one test (wildcards)

dotnet csharpier format .     # formatting; the Husky pre-commit hook formats staged .cs files (no tests on commit/push)

# Local stack, docker compose (needs .env: ./init.sh creates it and the admin password in user secrets)
./start.sh                    # SQL Server (localhost:2443), db-init, Liquibase migrate, seed
./start.sh migrate | seed | logs | down | reset
./start.ps1 [the same commands]   # PowerShell, the same as start.sh (aspire and aspire-reset too); ./init.ps1 as init.sh
# Or Aspire: SQL Server, migrations, seed and the API in one dashboard (no .env)
./start.sh aspire             # aspire run --project src/Punchcard.AppHost
aspire publish --project src/Punchcard.AppHost/Punchcard.AppHost.csproj -o infra   # Bicep: App Service + Azure SQL
dotnet run --project src/Punchcard.Api   # API alone: https://localhost:7219, Scalar at /docs (Development)

# Front (web/, React + Vite + shadcn): needs the API with profile http (dotnet run --project src/Punchcard.Api -lp http, :5176)
cd web && corepack enable && yarn install   # once
yarn dev                      # http://localhost:5173, Vite passes /api to the API
yarn api:gen                  # regenerate src/api/endpoints|models from /openapi/v1.json (never edit them by hand)
yarn build                    # into src/Punchcard.Api/wwwroot: the API serves the page (one host, no CORS)
yarn lint
./e2e.sh && (cd web && yarn e2e)   # Playwright on a separate compose stack (punchcard-e2e, :8095) with the demo seed; screenshots to docs/screens
./e2e.sh stop | start | status | logs | down   # ./e2e.ps1 the same (web/e2e/stack.sh, stack.ps1)
showcase/run.sh [stop | start | status | logs | down]   # to look at: database, seed, API with the page on :8090, no .env (showcase/README.md)

# Load test (k6): builds the API in Release, starts it with dotnet run, runs k6, stops the API
perf/run.sh                   # perf/k6/accounts.js; needs the compose database and .env

# New SQL files: never write the file name by hand. Every argument left out is asked for.
db/scripts/new-sql.sh [module] [table|function|view|procedure|audit|data] [name] [comment] [--dev]
#   e.g. new-sql.sh projects procedure project_archive  ->  db/changelog/04-projects/app.project_archive.procedure.sql
# PowerShell, the same file byte for byte: db/powershell/New-Sql.ps1 [the same] [-Dev]
```

## Architecture

**Logic lives in the database.** Every write is a stored procedure; reads are views and table functions in schema
`app`. Schemas: `app` (domain) and `audit` (`change_log`, `call_log`, `sign_in_log`). .NET does only what the database
cannot: password hashing (BCrypt) and password rules, because the database never sees a password.

**Procedure contract.** A write procedure takes `@user_id` (the signed-in person; NULL → THROW 50001) and returns
`@problems nvarchar(max) OUTPUT` (JSON list of `{number, pointer, detail}`) for invalid data, or `THROW`s for the other
refusals. Number ranges decide the HTTP status (`RefusedException`): 50xxx programming error 500, 51000–51299 400,
513xx 403, 514xx 404, 519xx 409. Every number is listed in `db/errors.md` — add new ones there.
Sign-in/session routines (`sign_in_account`, `session_start|check|end`, `sign_in_failed`, `audit.sign_in_log_add`) run
before there is a person and have no `@user_id`; `session_act_as|act_end` do, they are an owner's writes.

**Audit.** `audit.audit_trigger_create @schema, @table` generates an AFTER trigger that writes whole rows to
`audit.change_log`; it needs `id` and `changed_by` columns. On DELETE the audit takes `changed_by` from the deleted row,
so a procedure that deletes first updates `changed_by` to the person deleting. `app.accounts` has its own hand-written
trigger (`02-accounts/app.tr_accounts_audit.trigger.sql`) that ignores sign-in columns — do not regenerate it.
**Acting as somebody:** an owner may act as another account (`POST /api/auth/act-as`, `app.sessions.acting_as_account_id`).
`app.session_check` then gives that account and its roles, so `@user_id` and `changed_by` are that account; the owner is
`ICurrentPerson.ActedBy`. `DbSession` writes it to `audit.call_log.acted_by` and sets `SESSION_CONTEXT(N'acted_by')`
(read-only) on its connection, from which `audit.change_record` fills `audit.change_log.acted_by`. NULL: nobody acted
for the account.

**Liquibase layout** (`db/changelog.yaml`, recipe in `docs/dev/database-changes.md`): a folder per module,
`db/changelog/<nn>-<module>/` (`00-core`, `01-employees`, `02-accounts`, `03-auth`, `04-projects`, `05-assignments`,
`06-hours`, `07-months`, `08-reports`), one object per file named by its kind. `<nn>-<schema>.<table>.table.sql` and `<nn>-<name>.data.sql` run
once; `<schema>.<name>.function|view|procedure|trigger.sql` are `runOnChange`, edited in place. The changelog reads all
tables first, then functions, views, procedures, triggers and data, each over every module. No production yet: a table
is edited in place too, then `./start.sh reset` — say so when you do it.

**API (`src/Punchcard.Api`)** — vertical slices:
- `Features/<Area>/<Operation>.cs`: request, validation, Mediator `Command`/`Query` + `Handler`, endpoint mapping
  (`internal static void Map(RouteGroupBuilder)`). Areas register through `IEndpointGroup` classes
  (`AccountsEndpoints`, `AuthEndpoints`), found automatically. Routes are constants in `Common/ApiEndpoints.cs`, used by
  endpoints and tests.
- Writes: a procedure is a record implementing `IProcedure<TResult>` (name, parameters with types/lengths, result), e.g.
  `Features/Accounts/AccountProcedures.cs`, called with `DbSession.CallAsync`. `DbSession` adds `@user_id`/`@problems`,
  turns refusals into `RefusedException` and writes `audit.call_log`. Mediator `TransactionBehavior` wraps every command
  in one transaction (opened lazily on the first procedure call); `LoggingBehavior` logs every message's time.
- Reads: EF Core `Persistence/Read/ReadDbContext` maps only views and table functions (keyless, no tracking,
  `SaveChanges` throws); conditions as `IQueryable` extensions (`AccountQueries`); lists return
  `SliceResponse<T>(Content, HasMore)` via `ToSliceAsync`.
- Errors: `GlobalExceptionHandler` → ProblemDetails; refusals carry `problems`; built-in validation (`AddValidation`)
  gives `errors` by field.
- Security: session cookie `punchcard.session` holds a random key, the DB only its SHA-256 (`app.sessions`).
  `SessionMiddleware` fills `ICurrentPerson` (account id + roles, read on every request). Groups/endpoints use
  `.RequireSignedIn()` (401) and `.RequireCapability(Capability.ManageAccounts)` (403, 51300): endpoints check a
  capability (`Common/Capabilities.cs`, the table of `docs/domain-library.md`), never a role; `GET /api/auth/me`
  lists them. Sign-in: same 401 for every failure, lock after `SignIn__MaxFailedAttempts` wrong passwords for
  `SignIn__LockDuration`, every attempt in `audit.sign_in_log`.
- `--seed` runs `Seed/SeedAccounts` (accounts from `app.seed_accounts()`, roles from `app.seed_account_roles()`) as the
  `system` account, then the demo scenario named by `Seed__Scenario` (`Seed/Scenarios`, e.g. `software-house`: Bogus
  with a fixed seed, every write through the procedures as the person who would do it, password
  `Seed__ScenarioPassword`, skipped when it ran) and exits.

**Front (`web/`)**: React 19, Vite, TypeScript, Tailwind 4, shadcn/ui base-nova (Base UI), TanStack Query; the look from
the design `frontend-punchcard` (paper, navy, amber). The API client is generated by orval from `/openapi/v1.json`
(`src/api/endpoints|models`, never by hand) over `src/api/mutator.ts` (`ApiError` with `problems` and `errors`).
What a person sees comes from `capabilities` of `GET /api/auth/me`, never from roles. Screens, endpoints and gaps:
`docs/frontend.md`. `yarn build` writes into
`src/Punchcard.Api/wwwroot`; `Startup/Pipeline/SpaHosting.cs` serves it with a fallback to `index.html`.

**Other projects:** `src/Punchcard.ServiceDefaults` (OpenTelemetry, exports only when `OTEL_EXPORTER_OTLP_ENDPOINT` is
set), `src/Punchcard.AppHost` (Aspire 17; `PunchcardResources.AddLiquibase`/`WithDatabase`). Package versions only in
`Directory.Packages.props`. Adding a project the API references means copying it in `src/Punchcard.Api/Dockerfile`
before `restore`.

**Tests (`tests/Punchcard.Tests`)**: one SQL Server container per run (`ApiFactory`, collection `ApiCollection.Name`),
Liquibase from `db/Dockerfile`, tests share the database — use unique names (`TestAccounts.NewUsername`) and helpers in
`Infrastructure/` (`CreateAccountAsync`, `AddRoleAsync`, `SignedInClientAsync(ct, roles)`, `Client()` over https).
Tests that need a global state (e.g. no other owner) change it inside a transaction they roll back.

## Conventions

- Commits: conventional commits, small, each builds; **no Claude Code / Co-Authored-By trailer**. Commit only when asked;
  never push without asking.
- Comments and identifiers in English; the owner writes in Polish.
- `.instructions/` (git-ignored) holds task prompts for agents.
