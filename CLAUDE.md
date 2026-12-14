# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Punchcard: people record hours on projects. ASP.NET Core API on .NET 11 (SDK pinned in `global.json`), SQL Server
(the `mcr.microsoft.com/mssql/azure-sql-db-server` image everywhere: compose, Aspire, tests), Liquibase migrations.
Not a production project: the local database may be recreated from scratch at any time.
The domain (roles, rules, error numbers, what comes next) is in `docs/domain.md` and `docs/domain-library.md`: read
them before adding a rule, and use their error numbers.

Recipes, read the one that fits before starting such a task: [a write operation](docs/dev/write-operation.md),
[a read](docs/dev/read-operation.md), [changing the database](docs/dev/database-changes.md), [tests](docs/dev/testing.md).

## Commands

```bash
dotnet build Punchcard.slnx

# Tests: xUnit v3 on Microsoft.Testing.Platform; Testcontainers start SQL Server and run Liquibase (Docker needed).
cd tests/Punchcard.Tests
dotnet test                                                         # all
dotnet test -- --filter-class 'Punchcard.Tests.Security.SessionTest' # one class (repeat the option for more)
dotnet test -- --filter-method '*SignInCommandTest.ToString*'      # one test (wildcards)

dotnet csharpier format .     # formatting; the Husky pre-commit hook formats staged .cs files (no tests on commit/push)

# Local stack, docker compose (needs sql.env: ./init.sh creates it and the admin password in user secrets)
./start.sh                    # SQL Server (localhost:2443), db-init, Liquibase migrate, seed
./start.sh migrate | seed | logs | down | reset
./start.ps1 [the same commands]   # PowerShell, the same as start.sh (aspire and aspire-reset too); ./init.ps1 as init.sh
# Or Aspire: SQL Server, migrations, seed and the API in one dashboard (no sql.env)
./start.sh aspire             # aspire run --project src/Punchcard.AppHost
aspire publish --project src/Punchcard.AppHost/Punchcard.AppHost.csproj -o infra   # Bicep: App Service + Azure SQL
dotnet run --project src/Punchcard.Api   # API alone: https://localhost:7219, Scalar at /docs (Development)

# Load test (k6): builds the API in Release, starts it with dotnet run, runs k6, stops the API
perf/run.sh                   # perf/k6/accounts.js; needs the compose database and sql.env

# New changeset files (dated, numbered): never write the file name by hand. Every argument left out is asked for.
db/scripts/new-ddl.sh "feature name"     # db/changelog/2026/1-ddl/<yyyymmdd>-<nn>-<name>.sql
db/scripts/new-data.sh "feature name" [--dev]
db/scripts/new-routine.sh [view|function] [name] [comment]   # db/changelog/routines/<views|functions>/<name>.sql
# PowerShell, the same files byte for byte: db/powershell/New-Ddl.ps1, New-Data.ps1 [-Dev], New-Routine.ps1
```

## Architecture

**Logic lives in the database.** Every write is a stored procedure; reads are views and table functions in schema
`app`. Schemas: `app` (domain) and `audit` (`change_log`, `call_log`, `sign_in_log`). .NET does only what the database
cannot: password hashing (BCrypt) and password rules, because the database never sees a password.

**Procedure contract.** A write procedure takes `@user_id` (the signed-in person; NULL → THROW 50001) and returns
`@problems nvarchar(max) OUTPUT` (JSON list of `{number, pointer, detail}`) for invalid data, or `THROW`s for the other
refusals. Number ranges decide the HTTP status (`RefusedException`): 50xxx programming error 500, 51000–51299 400,
513xx 403, 514xx 404, 519xx 409. Every number is listed in `db/changelog/2026/errors.md` — add new ones there.
Sign-in/session routines (`sign_in_account`, `session_*`, `sign_in_failed`, `audit.sign_in_log_add`) run before there is
a person and have no `@user_id`.

**Audit.** `audit.audit_trigger_create @schema, @table` generates an AFTER trigger that writes whole rows to
`audit.change_log`; it needs `id` and `changed_by` columns. On DELETE the audit takes `changed_by` from the deleted row,
so a procedure that deletes first updates `changed_by` to the person deleting. `app.accounts` has its own hand-written
trigger (changeset 21) that ignores sign-in columns — do not regenerate it.

**Liquibase layout** (`db/changelog.yaml` includes everything in path order):
- `db/changelog/2026/1-ddl/<yyyymmdd>-<nn>-<name>.sql`: tables, procedures, triggers; one changeset per file, id = file
  name. Run once: a change to an applied changeset is a new file (or, since the DB may be reset, an in-place edit plus
  `./start.sh reset` — say so when you do it).
- `db/changelog/routines/views|functions/*.sql`: `runOnChange`, edit in place.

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
  `.RequireSignedIn()` (401) and `.RequireRole(AccountRole.Owner)` (403, 51300). Sign-in: same 401 for every failure,
  lock after `SignIn__MaxFailedAttempts` wrong passwords for `SignIn__LockDuration`, every attempt in
  `audit.sign_in_log`.
- `--seed` runs `Seed/SeedAccounts` (accounts from `app.seed_accounts()`, roles from `app.seed_account_roles()`,
  `user00001..` test users with `user512!`) as the `system` account and exits.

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
