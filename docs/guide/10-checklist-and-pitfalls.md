# 10. Checklist and pitfalls

## Before a commit

- [ ] The rule and its numbers are in `docs/domain.md` / `docs/domain-library.md`, or you said in the change that a
      number is new.
- [ ] Every new SQL file was written by `db/scripts/new-sql.sh` (or `db/powershell/New-Sql.ps1`), not named by hand.
- [ ] No `GO` in any file; `CREATE SCHEMA` and the like through `EXEC (N'...')`.
- [ ] The comment above the object says the rule, what a repeat does, and every number in the order of the code.
- [ ] `@user_id` first with `THROW 50001`, `SET NOCOUNT, XACT_ABORT ON`, `@problems` last and `NULL` at the end.
- [ ] Invalid data in `@problems`, all at once, with pointers; the rest with `THROW` in the right range.
- [ ] Every new number has its row in `db/errors.md`; existing numbers list the new procedure.
- [ ] `changed_by = @user_id` and `changed_at` on every insert and update; before a `DELETE`, an update of `changed_by`.
- [ ] A check against stored data that two calls could pass at once reads `WITH (UPDLOCK, HOLDLOCK)`.
- [ ] A repeat changes nothing and is not an error.
- [ ] Dates from `app.company_today()`, moments in UTC.
- [ ] A new table: named constraints, `id`, `changed_by`, `changed_at`, a comment, and its audit trigger.
- [ ] A changed table or data file: `./start.sh reset`, and the commit says so.
- [ ] A new view shows only what every reader may see; `audit` only through a view.
- [ ] Tests: the happy path, a repeat, every refusal with its number, nothing written after a refusal, 403 and 401.
- [ ] `dotnet test` passes, from `tests/Punchcard.Tests`.
- [ ] `dotnet csharpier format .` (the pre-commit hook formats staged `.cs` files too).

## Symptoms and causes

| Symptom | Cause | What to do |
|---|---|---|
| `./start.sh migrate` stops with `ValidationFailedException ... changesets check sum ... was: ... but is now: ...` | A table or data file changed after it ran in this database. | `./start.sh reset`, then `./start.sh`. Never edit `DATABASECHANGELOG`. |
| Liquibase: `Incorrect syntax near 'GO'.` | A `GO` in a file; the file is one batch. | Remove it. Split statements that must be alone with `EXEC (N'...')`. |
| Liquibase: `Unexpected formatting in formatted changelog '...' at line N.` | A comment line that starts with a word Liquibase reads, such as `-- comment ...`. | Start the sentence with another word. |
| Every test fails at the start with `Liquibase update failed (1)` | A SQL file is broken; the tests build the database from all of them. | Read Liquibase's output in the error: it names the file and the line. |
| The client gets 500, the call log says `error` with a number such as 50001 | A programming error: the procedure was called without `@user_id`, or an audit routine wrongly. | Look at the record and the handler; `@user_id` comes only from `DbSession`. |
| The client gets 500, the call log says `error` with 547 or 2627 | A foreign key, `CHECK` or unique constraint fired: the procedure missed a check. | Add the check to the procedure with a number, so the client gets 400, 404 or 409. |
| A refusal comes with the wrong status | The number is in the wrong range (`RefusedException`). | Take a number from the right range and fix `db/errors.md`. |
| After a `DELETE`, `audit.change_log` names the wrong person | `changed_by` was not updated before the delete. | `UPDATE ... SET changed_by = @user_id` first, then `DELETE`. |
| A change has no row in `audit.change_log` | The table has no audit trigger, or the `UPDATE` changed nothing (a repeat). | `new-sql.sh <module> audit <table>`; a repeat is right to write nothing. |
| Sign-ins fill the change log, or account changes vanish from it | Somebody generated the audit trigger for `app.accounts`. | Restore `02-accounts/app.tr_accounts_audit.trigger.sql`; never generate one for that table. |
| A rule holds in tests but breaks under load | The check reads without locks. | `WITH (UPDLOCK, HOLDLOCK)` on what the check reads. |
| A test passes alone and fails in the full run | It counts rows of a table or expects it empty; the database is shared. | Assert only on your own data, with unique names. |
| A date rule is wrong after midnight | The procedure used the UTC date. | `app.company_today()`. |
| A call by hand in VS Code works, but the change has no row in `audit.call_log` | Only `DbSession` writes the call log. | Nothing to fix: that is how it works. |

---
Previous: [9. Testing](09-testing.md) · [Contents](README.md) · Next: [11. Glossary](11-glossary.md)
