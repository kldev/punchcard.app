# The SQL Server guide

A guide book for a developer who opens this repository for the first time and works without an AI agent. It explains
why the logic of Punchcard lives in SQL Server, how the database is laid out, and how to add a table, a read or a write
the way the rest of the code does it, with examples from the repository.

The short step lists are the recipes in [docs/dev](../dev/): [a write](../dev/write-operation.md),
[a read](../dev/read-operation.md), [changing the database](../dev/database-changes.md), [tests](../dev/testing.md).
This guide explains them; once you know why, the recipes are enough.

Read in this order. Chapters 1 to 4 are the background; chapter 5 is the one you will come back to.

| # | Chapter | What it is about |
|---|---|---|
| 1 | [Why the logic lives in the database](01-why-the-database.md) | What SQL Server does, what .NET does, and the way of one write from HTTP to the audit. |
| 2 | [The environment](02-environment.md) | Starting the database, connecting to it from VS Code, and the queries you will run every day. |
| 3 | [Layout and Liquibase](03-layout-and-liquibase.md) | Modules, file names, phases of the changelog, the file generator, and when to reset. |
| 4 | [Tables](04-tables.md) | The conventions of a table, shown on `app.projects`. |
| 5 | [Write procedures](05-write-procedures.md) | The contract of a write: problems or a refusal, locks, repeats, deletes, versions, JSON input. |
| 6 | [Reads](06-reads.md) | Views and table functions, and how the API reads them with EF Core. |
| 7 | [Audit and the call log](07-audit-and-call-log.md) | What the audit triggers record, what `DbSession` logs, and how to read the history of a row. |
| 8 | [An exercise from scratch](08-exercise-from-scratch.md) | One new operation, ending an assignment, through every step from the rule to the tests. |
| 9 | [Testing](09-testing.md) | One container per run, a shared database, procedures called straight or over HTTP. |
| 10 | [Checklist and pitfalls](10-checklist-and-pitfalls.md) | What to check before a commit, and a table of symptoms with their causes. |
| 11 | [Glossary](11-glossary.md) | The words of this project: refusal, problems, pointer, slice, changeset and the rest. |

The domain itself (people, projects, hours, months, who may do what) is in [docs/domain.md](../domain.md) and
[docs/domain-library.md](../domain-library.md); every error number is in [db/errors.md](../../db/errors.md).
