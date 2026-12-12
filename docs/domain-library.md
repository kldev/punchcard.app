# Requirements, rules and the domain library

What [Punchcard](../README.md) must do, the rules it keeps, the values of every enum, and how the code is built.
**Status: design.** Classes are named and described here, not written yet. The meaning of each thing and the example data
are in [domain.md](domain.md).

## Is there a domain at all?

Yes, but a small one, and on purpose not the usual kind.

Most of what matters happens in one place: **a cell is saved only if the day stays within 24 hours,
the month is open, the person is assigned and nobody changed the cell in the meantime.** Each of these needs the current
state of the database, and two saves at the same moment could break them. They are checked by the procedure that writes the
week, in one transaction.

What is left for C# is still worth a library:

- **values**: hours in quarters, a week, a month, a period of a report, a username;
- **flows**: which status of a month or a project can follow which, and who may take the step;
- **checks of what was typed**, all reported together;
- **permissions**: which buttons a person sees, which reports they may open.

These need only the request and the person, so they are tested in milliseconds without Docker. The endpoint, the list of
buttons and the tests ask the same class and cannot disagree.

The domain therefore has **no objects that are loaded, changed and saved**. It holds records, enums and pure functions. About
25 types in all.

## Requirements

**Source**: *asked* means it came from the owner; *proposal* means it was added while planning and can be dropped.

| No. | Requirement | Source |
|---|---|---|
| R1 | The system keeps employees and projects. | asked |
| R2 | An employee is assigned to a project from one date to another; the end may be open. | asked |
| R3 | An employee records only work on projects. Absences, leave and days off are not recorded. | asked |
| R4 | A person types **the total hours** on a project on a day. | asked |
| R5 | Hours are kept in one table and a week is saved with one `MERGE`; earlier numbers are not kept. | asked |
| R6 | The system calculates the hours of a person in each week, per project. | asked |
| R7 | Reports show how many hours a project took, summed over all people. | asked |
| R8 | Projects with nobody assigned are normal and appear in reports. | asked |
| R9 | Every user of the system is an employee and signs in with a username and password. | asked |
| R10 | An account has roles: employee, manager, owner. | asked |
| R11 | A person records hours only for themself. | asked |
| R12 | At the end of a month the supervisor approves the hours or returns them. | asked |
| R13 | A decision can have a comment; returning requires one. | asked |
| R14 | A cell changed elsewhere since the page read it is not overwritten silently. | proposal |
| R15 | A day of one person has at most 24 hours across projects. | proposal |
| R16 | A week is saved at once, all or nothing; saving it twice changes nothing the second time. | proposal |
| R17 | Reports show approved hours and hours not yet approved separately. | proposal |
| R18 | Every report can be downloaded as CSV. | proposal |
| R19 | A project can have planned hours, to compare with the hours it took. | proposal |
| R20 | The demo data are 6 people and 20 projects, as in [domain.md](domain.md#example-6-people-20-projects). | asked |

## Values of enums

Every enum is stored in the database as its **code**, a short lower-case text, never as a number, so the data read the same
in SQL, in logs and in the API. The C# name is the code in PascalCase.

### Role

| Code | Means |
|---|---|
| `employee` | records and sends own hours; every account has it |
| `manager` | runs projects and assignments; reads all hours; opens project reports |
| `owner` | runs people and accounts; everything a manager can; approves months of people without a supervisor; reopens approved months |

Being a **supervisor** is not a role. It follows from `supervisorId` of the employees and is read from the database.

### Account status

| Code | Means | Can sign in |
|---|---|---|
| `active` | normal | yes |
| `blocked` | blocked by an owner, or employment ended | no; open sessions end |

Being locked for 15 minutes after 5 wrong passwords is not a status. It is a time in `lockedUntil`.

### Project status

| Code | Means | Assign people | Hours can change |
|---|---|---|---|
| `planned` | will start later | yes | no |
| `active` | work is going on | yes | **yes** |
| `on_hold` | stopped for some time | yes | no |
| `closed` | finished; final | no | no |

```mermaid
stateDiagram-v2
    direction LR
    [*] --> planned: created
    planned --> active: start
    active --> on_hold: hold
    on_hold --> active: resume
    planned --> closed: close · never started
    active --> closed: close · assignments end
    on_hold --> closed: close · assignments end
    closed --> [*]
```

`closed` is final. A project closed by mistake is fixed by a new project; that keeps reports of past periods unchanged.

### Month status

| Code | Means | Hours can change |
|---|---|---|
| `draft` | being filled in | yes |
| `submitted` | sent, waiting for a decision | no |
| `approved` | approved | no |
| `returned` | returned with a comment | yes |

### Month action

| Code | From | To | Who | Comment |
|---|---|---|---|---|
| `send` | `draft`, `returned` | `submitted` | the person | optional |
| `take_back` | `submitted` | `draft` | the person | optional |
| `approve` | `submitted` | `approved` | current supervisor; owner for people without one | optional |
| `return` | `submitted` | `returned` | current supervisor; owner for people without one | **required** |
| `reopen` | `approved` | `returned` | owner | **required** |

Nobody takes `approve`, `return` or `reopen` on their own month.

### Capability

What a person may do, from their roles. The page builds its menu from this list.

| Code | employee | manager | owner |
|---|---|---|---|
| `record_own_hours` | ✓ | ✓ | ✓ |
| `read_all_hours` | | ✓ | ✓ |
| `manage_projects` | | ✓ | ✓ |
| `manage_assignments` | | ✓ | ✓ |
| `open_project_reports` | | ✓ | ✓ |
| `manage_people` | | | ✓ |
| `manage_accounts` | | | ✓ |
| `decide_without_supervisor` | | | ✓ |
| `reopen_month` | | | ✓ |

Reading and deciding about the hours of one's own people is not a capability: it depends on who reports to whom.

## Where a rule belongs

| The rule needs | It lives in | Examples |
|---|---|---|
| only the request, or the request and the person | **Domain** | hours in quarters, a cell twice in one save, a comment to return, a username format, which month action can follow which |
| the current state of the database | **procedure** | cell changed elsewhere, 24 hours a day, assignment covers the day, month is open, username is free, last owner |
| which rows a person may see | **query filter of the read context in .NET** | own hours only; a supervisor reads their people |

When in doubt: **if two people acting at the same moment could break the rule, it belongs in the procedure.**

## Rules

Each rule has a number used everywhere: in the domain, in the procedure and in the answer of the API. The ranges give the
HTTP status.

| Range | HTTP | Means |
|---|---|---|
| 50001–50099 | 500 | a fault of the system, not of the person |
| 51000–51299 | 400 | something to correct |
| 51300–51399 | 403 | not allowed |
| 51400–51499 | 404 | not found, or not visible |
| 51900–51999 | 409 | the state changed or does not allow it |

### Hours

| No. | Rule | Where |
|---|---|---|
| 51001 | Hours are from 0 to 24, in steps of 15 minutes. | domain and procedure |
| 51002 | A cell appears once in a save. | domain and procedure |
| 51003 | A note has at most 500 characters. | domain and procedure |
| 51004 | The day is not in the future. | domain and procedure |
| 51005 | The person has an assignment to the project that covers the day. | procedure |
| 51006 | The project is active. | procedure |
| 51007 | A save has at least one and at most 200 cells, all in the week of the request. | domain |
| 51008 | After the save, all projects of the day together are at most 24 hours. The answer has the current total. | procedure |
| 51009 | The person is employed on that day. | procedure |
| 51901 | The month of the day is `draft` or `returned`, or does not exist yet. | procedure |
| 51906 | The cell was not changed elsewhere since the page read it. The answer has the current number. | procedure |

Nothing is written unless every cell of the save passes. Saving has no employee in the request. The person comes from the
session as `@user_id`, and the procedure writes hours only for that user.

### Projects and assignments

| No. | Rule | Where |
|---|---|---|
| 51020 | A code is 2 to 20 upper-case letters, digits or dashes, and starts with a letter. | domain |
| 51021 | A name has 1 to 100 characters. | domain |
| 51022 | The end of a project or an assignment is not before its start. | domain |
| 51023 | Planned hours, when given, are more than 0. | domain |
| 51024 | An assignment fits within the dates of the project and the employment. | procedure |
| 51025 | Two assignments of one person to one project do not overlap. | procedure |
| 51026 | An assignment is not shortened past a day with hours above zero. The answer lists the days. | procedure |
| 51027 | An assignment with hours is ended, not deleted. | procedure |
| 51903 | The project status change is allowed by the diagram above. | domain and procedure |
| 51907 | A project is not closed while it has hours after its last day. | procedure |
| 51908 | The code of a project is unique. | procedure |
| 51401 | The project exists. | procedure |

### Months and comments

| No. | Rule | Where |
|---|---|---|
| 51040 | A month is sent on its last day or later. | domain and procedure |
| 51041 | A month is sent only with more than zero hours. | procedure |
| 51042 | Returning and reopening require a comment. | domain and procedure |
| 51044 | A comment has 1 to 2 000 characters. | domain and procedure |
| 51902 | The action is allowed in the current status, and the version is the one the person saw. | domain and procedure |
| 51302 | Nobody decides about their own month. | domain and procedure |
| 51304 | Only the current supervisor decides; an owner for people without one. | procedure |
| 51403 | The month exists and is visible to the person. | procedure |

### People and accounts

| No. | Rule | Where |
|---|---|---|
| 51050 | A username has 3 to 32 characters: lower-case letters, digits, dot, dash and underscore. It is kept in lower case. | domain |
| 51051 | A password has 12 to 128 characters. | domain |
| 51052 | A password is not the username. | domain |
| 51053 | Changing one's own password needs the current one. | procedure |
| 51054 | An employee's name has 1 to 100 characters; the end of employment is not before its start. | domain |
| 51904 | A username is unique without regard to letter case. | procedure |
| 51905 | At least one active owner always remains. | procedure |
| 51303 | Nobody blocks their own account or changes their own roles. | domain and procedure |
| 51404 | The employee exists. | procedure |

A wrong username or password gives 401 with the same message for both, so nobody can find out which usernames exist.

### Reports

| No. | Rule | Where |
|---|---|---|
| 51060 | A period has a start and an end, the end not before the start, at most 366 days. | domain |
| 51301 | Project reports need `open_project_reports`; the week report of other people needs `read_all_hours` or being their supervisor. | domain and procedure |

### Always

| No. | Rule | Where |
|---|---|---|
| 50001 | A call without `@user_id` is refused. | procedure |
| 51300 | An action the person's roles do not allow is refused. | domain and procedure |

## The domain library

`Punchcard.Domain` references nothing but .NET itself: no ASP.NET Core, no EF Core, no SQL client, no configuration and **no
clock**. A rule that depends on today gets the date as a parameter.

```text
src/Punchcard.Domain/
  Errors/
    Problem              number, pointer to the field, message
    Problems             collects problems; ThrowIfAny
    RefusedException     carries all problems; the API turns it into ProblemDetails
    ErrorNumbers         every number above as a named constant
  Access/
    Role                 employee, manager, owner
    RoleSet              the roles of one account; always contains employee
    Capability           the list above
    Permissions          RoleSet -> capabilities; Can(capability)
    Actor                employee id and roles of the signed-in person
  Time/
    Hours                minutes in steps of 15; Parse("7:30" | "7,5" | "7.5" | "8"); ToString() as 7:30
    Week                 ISO year and week; Monday to Sunday; the months it touches
    MonthKey             year and month; first and last day; IsOver(today)
    Period               from and to for reports; at most 366 days
  Accounts/
    AccountStatus        active, blocked
    Username             normalized to lower case; format rule
    PasswordRules        length and not the username; the password itself is never kept in a type that is logged
    AccountRules         own account cannot be blocked; own roles cannot change
  People/
    EmployeeData         name and dates of employment, checked
  Projects/
    ProjectStatus        planned, active, on_hold, closed
    ProjectFlow          allowed changes of status; AllowsHours, AllowsAssignments
    ProjectData          code, name, dates, planned hours, checked
    AssignmentPeriod     from and an open or closed to; Contains(day); Overlaps(other)
  Hours/
    HoursCell            project, day, hours, note, the row version it was based on
    WeekSave             the week and its changed cells, checked against today: all problems at once
  Months/
    MonthStatus          draft, submitted, approved, returned
    MonthAction          send, take_back, approve, return, reopen
    MonthRelation        own, supervised, other; read from the database, passed in
    MonthFlow            next status for an action; which actions a person sees
    CommentRules         required for return and reopen; length
```

Every type with a code has `Code` and `FromCode`, and a test that the codes are the same as the check constraints in the
database.

### How the rules are used

- `MonthFlow.ActionsFor(status, relation, roleSet)` gives the buttons of a month. The page shows exactly these, and the
  endpoint refuses anything else with the same number, before the procedure is called.
- `ProjectFlow.AllowsHours(status)` greys out rows of the hours sheet. The procedure checks it again with 51006.
- `Hours.Parse` is used by the endpoint for typed text. The sheet in the browser has its own parser in TypeScript, with the
  same table of cases tested on both sides.

### One write, step by step

```mermaid
sequenceDiagram
    autonumber
    participant E as SaveWeek endpoint
    participant D as Punchcard.Domain
    participant M as Mediator pipeline
    participant P as Procedure

    E->>D: WeekSave.Check with today
    D-->>E: problems or a checked save
    alt problems
        E-->>E: 400 with all of them
    else checked
        E->>M: SaveWeek command with the actor
        M->>M: transaction
        M->>P: save the changed cells
        P->>P: rules that need the database
        alt refused
            P-->>E: all numbers together · each with its cell
        else written
            P-->>E: current cells · days · week
        end
    end
```

At most two rounds of problems reach the person: first what the domain sees in the request, then what the procedure sees in
the database. Each round has all its problems at once.

## Rules written twice

Rules marked *domain and procedure* are written in C# and in SQL. The domain gives a fast answer with all problems at once;
the procedure is the guarantee, because a request can bypass the page and two requests can race.

They cannot drift apart because an **agreement test** runs each case against both: every month status with every action and
relation, every project status with every change, hours of 0, 0:15, 7:20, 24:00 and 24:15, a cell twice in one save, notes of 500 and 501 characters.
The domain and the procedure must give the same number, or both accept.

## Building the project

```text
Punchcard.slnx
global.json                   .NET 10 SDK
Directory.Build.props         net10.0, nullable, warnings as errors, analyzers
Directory.Packages.props      all package versions in one place
.editorconfig  .csharpierrc
src/
  Punchcard.Domain/           no packages
  Punchcard.Api/              references Punchcard.Domain; ASP.NET Core, EF Core for reads, Dapper for procedures, Mediator, Serilog, OpenTelemetry
db/                           Liquibase changelog: tables, views, procedures, policies, demo data
web/                          TanStack Start, HeroUI v3, Yarn
tests/
  Punchcard.Domain.Tests/     references Punchcard.Domain only; no Docker
  Punchcard.Api.Tests/        the API and the procedures on a real database container
  e2e/                        Playwright against the whole stack
infrastructure/               Docker Compose, Grafana dashboards, k6
```

```mermaid
flowchart LR
    domain["<b>Punchcard.Domain</b><br/>values · flows · checks"]
    api["<b>Punchcard.Api</b><br/>slices · Mediator · EF Core reads"]
    db[("<b>db</b><br/>hours · MERGE · user_id")]
    web["<b>web</b><br/>hours sheet · reports"]
    dt["Punchcard.Domain.Tests"]
    at["Punchcard.Api.Tests"]

    api --> domain
    api -->|"procedures and views"| db
    web -->|"HTTP"| api
    dt --> domain
    at --> api
    at --> db

    classDef heart fill:#fff4e5,stroke:#b35c00,color:#3a1f00
    classDef proc fill:#eef4ff,stroke:#1e4f91,color:#0b1f3a
    class domain heart
    class api,web,dt,at proc
```

An arrow means "uses". Nothing uses the API from inside, and the domain uses nothing.

| Step | Command | Needs |
|---|---|---|
| Build | `dotnet build Punchcard.slnx` | .NET 10 SDK |
| Domain tests | `dotnet test tests/Punchcard.Domain.Tests` | nothing else; seconds |
| API and database tests | `dotnet test tests/Punchcard.Api.Tests` | Docker; one database container for all tests |
| Database | Liquibase in a container, run by Compose before the API starts | Docker |
| Front | `yarn install`, `yarn dev`, `yarn test` in `web/` | Node 24, Yarn 4 |
| Everything | `docker compose up` in `infrastructure/` | Docker |
| Format | `dotnet csharpier check .`, Biome in `web/` | |

A test in `Punchcard.Domain.Tests` checks that the domain assembly references only `System.*`, so a package cannot slip in.

## Tests of the domain

- every value: `Hours` parsing and steps, `Week` across months and years, `MonthKey.IsOver`, `Period` limits, `Username`
  normalization;
- every flow as a full table: each status with each action, expected next status or number;
- `Permissions` for each combination of roles;
- each `Check` returns **all** problems of a request, not the first;
- codes of every enum equal the check constraints in the database (read from a file generated by the database tests).

## What the domain does not contain

- sums and reports: they are views on the hours table;
- who reports to whom, and whether a person has an assignment: read from the database, passed in when needed;
- hashing passwords and sessions: ASP.NET Core in the API;
- anything about HTTP, SQL, logging or time zones.
