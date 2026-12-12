# Recipe: a new read

A read is a view (or table function) in schema `app`, a row class, and a Mediator query. The pattern to copy:
`app.sign_in_history` → `SignInHistoryRow` → `ListSignIns.cs` → `ListSignInsTest.cs`.

1. **View** — `db/changelog/routines/views/<name>.sql`: `db/scripts/new-routine.sh view <name> "<comment>"` (or
   `db/powershell/New-Routine.ps1`; both ask for what is left out) writes the file with its header
   `--changeset developer:app.<name> runOnChange:true splitStatements:false`, `CREATE OR ALTER VIEW app.<name>`. Edit the
   file in place later: it runs again. Model: `routines/views/sign_in_history.sql`.
   - Only what a reader may see: no `password_hash`, no secrets. Tables of schema `audit` are read through a view in `app`.
   - A parameterised read is a table function in `routines/functions/` (model: `seed_accounts.sql`).
2. **Row** — `Persistence/Read/<Name>Row.cs`, one class per file, `[Column("snake_name")]` on every property,
   `DateTime` columns are read as UTC (`UtcDateTimeConverter`).
3. **Mapping** — in `ReadDbContext`: a `IQueryable<...Row>` property and in `OnModelCreating`
   `e.HasNoKey(); e.ToView("<name>", "app");`. A table function: `HasDbFunction(...).HasName(...).HasSchema("app")` and a
   method returning `FromExpression(...)` (see `SeedAccounts`).
4. **Conditions** used in more than one place become `IQueryable` extensions (`Persistence/Read/AccountQueries.cs`);
   ordering with `Common/Queryables.OrderBy(key, descending)`.
5. **Slice** — `Features/<Area>/<Operation>.cs`, as `ListAccounts.cs` / `ListSignIns.cs`:
   - `Request` (query string, `[AsParameters]`) validated by the built-in validation: `[Range]`, `[AllowedValues]`,
     `IValidatableObject` for lists of codes; 400 with `errors` by field.
   - `Query : IQuery<SliceResponse<Response>>` with the already parsed values; `Handler(ReadDbContext db)`.
   - A list ends with a stable order (`ThenBy(id)`), `Select` into `Response`, `.ToSliceAsync(page, pageSize, ct)`
     (`Slices.DefaultPageSize` 25, `MaxPageSize` 100). The answer has `content` and `hasMore`, no total.
   - A missing parent is 404: `throw new RefusedException([new Problem(51404, null, "...")])`.
   - Queries run without a transaction (`TransactionBehavior` lets them through).
6. **Tests** — order, filters, two slices with `hasMore`, 400 per invalid parameter, role and session checks.
