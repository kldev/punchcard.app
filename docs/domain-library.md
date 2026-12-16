# Requirements and rules

What [Punchcard](../README.md) must do, the rules it keeps, the values of every enum, and where each rule is checked.
The meaning of each thing and the example data are in [domain.md](domain.md).

## No domain library

Punchcard is a small CRUD system in vertical slices, with **its logic in the database**. There is no separate domain
project.

Most of what matters happens in one place: **a cell is saved only if the day stays within 24 hours, the month is open, the
person is assigned and nobody changed the cell in the meantime.** Each of these needs the current state of the database,
and two saves at the same moment could break them. They are checked by the procedure that writes the week, in one
transaction.

What .NET adds lives **in the slice** (`Features/<Area>/<Operation>.cs`) or, when two slices share it, in a small static
class in `Common/` or `Security/` (`Username`, `PasswordRules`, `AccountRole`): checks of what was typed, all reported
together, and the rules the database cannot check because it never sees the value (a password).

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

What a person may do, from their roles. The page builds its menu from this list: `GET /api/auth/me` gives it, with
`hasPeople` (somebody reports to the person) and no capability until a temporary password is changed. Endpoints check
a capability, not a role (`RequireCapability`).

| Code | employee | manager | owner |
|---|---|---|---|
| `record_own_hours` | ✓ | ✓ | ✓ |
| `read_all_hours` | | ✓ | ✓ |
| `read_people` | | ✓ | ✓ |
| `manage_projects` | | ✓ | ✓ |
| `manage_assignments` | | ✓ | ✓ |
| `open_project_reports` | | ✓ | ✓ |
| `manage_people` | | | ✓ |
| `manage_accounts` | | | ✓ |
| `act_as_employee` | | | ✓ |
| `decide_without_supervisor` | | | ✓ |
| `reopen_month` | | | ✓ |

Reading and deciding about the hours of one's own people is not a capability: it depends on who reports to whom.

## Where a rule belongs

| The rule needs | It lives in | Examples |
|---|---|---|
| a value the database never sees | **the API only** | password length, password is not the username |
| the current state of the database | **procedure** | cell changed elsewhere, 24 hours a day, assignment covers the day, month is open, username is free, last owner |
| only the request | **procedure**, and **the API** too when an early answer with all problems helps | hours in quarters, a cell twice in one save, a comment to return, a username format |
| which roles a person has | **the API** (`RequireCapability`, 51300), and the procedure when the rule is finer than a role | own roles cannot change, nobody decides about their own month |
| which rows a person may see | **query filter of the read context in .NET** | own hours only; a supervisor reads their people |

When in doubt: **if two people acting at the same moment could break the rule, it belongs in the procedure.** A rule the API
checks first is still checked by the procedure: a request can skip the page, and the procedure is the guarantee.

## Rules

Each rule has a number used everywhere: in the procedure, in the API and in its answer. The ranges give the HTTP status.
Every number a procedure raises is also listed in `db/errors.md`.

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
| 51001 | Hours are from 0 to 24, in steps of 15 minutes. | API and procedure |
| 51002 | A cell appears once in a save. | API and procedure |
| 51003 | A note has at most 500 characters. | API and procedure |
| 51004 | The day is not in the future. | API and procedure |
| 51005 | The person has an assignment to the project that covers the day. | procedure |
| 51006 | The project is active. | procedure |
| 51007 | A save has at least one and at most 200 cells, all in the week of the request. | procedure |
| 51008 | After the save, all projects of the day together are at most 24 hours. The answer has the current total. | procedure |
| 51009 | The person is employed on that day. | procedure |
| 51901 | The month of the day is `draft` or `returned`, or does not exist yet. | procedure |
| 51906 | The cell was not changed elsewhere since the page read it. The answer has the current number. | procedure |

Nothing is written unless every cell of the save passes. Saving has no employee in the request. The person comes from the
session as `@user_id`, and the procedure writes hours only for that user.

### Projects and assignments

| No. | Rule | Where |
|---|---|---|
| 51020 | A code is 2 to 20 upper-case letters, digits or dashes, and starts with a letter. It is kept in upper case. | API and procedure |
| 51021 | A name has 1 to 100 characters. | procedure |
| 51022 | The end of a project or an assignment is not before its start. | procedure |
| 51023 | Planned hours, when given, are more than 0, in steps of 15 minutes. | API and procedure |
| 51024 | An assignment fits within the dates of the project and the employment. | procedure |
| 51025 | Two assignments of one person to one project do not overlap. | procedure |
| 51026 | An assignment is not shortened past a day with hours above zero. The answer lists the days. | procedure |
| 51027 | An assignment with hours is ended, not deleted. | procedure |
| 51028 | A project status is `planned`, `active`, `on_hold` or `closed`. | API and procedure |
| 51903 | The project status change is allowed by the diagram above. | procedure |
| 51907 | A project is not closed while it has hours after its last day. | procedure |
| 51908 | The code of a project is unique. | procedure |
| 51912 | A closed project does not change: not its name, dates nor planned hours, nor its assignments. | procedure |
| 51401 | The project exists. | procedure |
| 51402 | The assignment exists. | procedure |

### Months and comments

| No. | Rule | Where |
|---|---|---|
| 51040 | A month is sent on its last day or later. | API and procedure |
| 51041 | A month is sent only with more than zero hours. | procedure |
| 51042 | Returning and reopening require a comment. | API and procedure |
| 51044 | A comment has 1 to 2 000 characters. | API and procedure |
| 51902 | The action is allowed in the current status, and the version is the one the person saw. | procedure |
| 51302 | Nobody decides about their own month. | API and procedure |
| 51304 | Only the current supervisor decides; an owner for people without one. | procedure |
| 51300 | Only an owner reopens a month (`reopen_month`). | API (`RequireCapability`) and procedure |
| 51403 | The month exists and is visible to the person: their own, of their people now, or any for a manager and an owner. | procedure, and the API for reads |

Every action goes through one procedure, `app.month_act`, with the flow above; the procedure of each action
(`app.month_send`, `app.month_take_back`, `app.month_approve`, `app.month_return`, `app.month_reopen`) only names it. It
locks the month row as saving hours does. A repeated action with the same version is refused (409, 51902): there is no
silent success. Several months are approved at once each on its own (`POST /api/months/approve`); a comment without
an action is `app.month_comment_add`.

### People and accounts

| No. | Rule | Where |
|---|---|---|
| 51050 | A username has 3 to 32 characters: lower-case letters, digits, dot, dash and underscore. It is kept in lower case. | API and procedure |
| 51051 | A password has 6 to 128 characters; the minimum is a setting (`Passwords__MinLength`). | API only |
| 51052 | A password is not the username. | API only |
| 51057 | A password has at least one letter and one digit; a setting can turn it off (`Passwords__RequireLetterAndDigit`). | API only |
| 51058 | An account status is `active` or `blocked`. | API and procedure |
| 51053 | Changing one's own password needs the current one. | API only |
| 51054 | An employee's name has 1 to 100 characters; the end of employment is not before its start. | procedure |
| 51055 | A role is `employee`, `manager` or `owner`. | API and procedure |
| 51056 | Every account keeps the `employee` role. | procedure |
| 51904 | A username is unique without regard to letter case. | procedure |
| 51905 | At least one active owner always remains. | procedure |
| 51910 | An employee has at most one account. | procedure |
| 51911 | A supervisor is not the employee and does not report to them, directly or not. | procedure |
| 51303 | Nobody blocks their own account or changes their own roles. | procedure |
| 51305 | Nobody resets their own password; they change it with the current one. | procedure |
| 51306 | After a reset, the account only changes its password, reads who it is and signs out until the change. | API |
| 51307 | Nobody acts as themself; only an owner acts as another account (`act_as_employee`, else 51300). | API and procedure |
| 51308 | Acting as another account, the owner does not change its password. | API |
| 51913 | A session acts as one account at a time: the owner returns to themself first. | procedure |
| 51404 | The employee exists. | procedure |
| 51405 | The account exists. | procedure, and the API for reads |
| 51406 | The supervisor exists. | procedure |

A wrong username or password gives 401 with the same message for both, so nobody can find out which usernames exist.

### Notifications

| No. | Rule | Where |
|---|---|---|
| 51408 | A person marks read or deletes only their own notifications. | procedure |
| 51310 | Acting as another account, the owner reads its notifications but changes none. | API |

The procedures of the events write the notifications in their own transaction, to an account, never to the person who
acted (`app.notify_month`, `app.notify_assignment`):

| Event | Who is told |
|---|---|
| a month sent, or sent again after a return | who decides: the supervisor's account; without a supervisor, every active owner but the person (`app.month_deciders`) |
| a month approved, returned or reopened | the person, with the comment |
| a comment without an action | the other side: written by the person, who decides; by anyone else, the person |
| an assignment created, its dates changed, deleted | the person it is for |

Taking a month back tells nobody. Nobody is told of a locked account or a project without people, and there are no
settings of what one is told. The text is written whole when it happens; the person deletes a notification for good.

### Reports

| No. | Rule | Where |
|---|---|---|
| 51060 | A period has a start and an end, the end not before the start, at most 366 days. | API (reports are reads) |
| 51301 | Project reports need `open_project_reports`; the week report of other people needs `read_all_hours` or being their supervisor. | API (reports are reads) |

### Always

| No. | Rule | Where |
|---|---|---|
| 50001 | A call without `@user_id` is refused. | procedure |
| 51300 | An action the person's roles do not allow is refused. | API (`RequireCapability`), and the procedure for finer rules |

## One write, step by step

```mermaid
sequenceDiagram
    autonumber
    participant E as SaveWeek endpoint
    participant H as Handler in the slice
    participant M as Mediator pipeline
    participant P as Procedure

    E->>E: built-in validation of the request
    E->>M: SaveWeek command
    M->>M: transaction
    M->>H: the command
    H->>H: checks of the request that help the page
    alt problems
        H-->>E: 400 with all of them
    else checked
        H->>P: the changed cells with user_id
        P->>P: every rule, also those the handler checked
        alt refused
            P-->>E: all numbers together · each with its cell
        else written
            P-->>E: current cells · days · week
        end
    end
```

At most two rounds of problems reach the person: first what the API sees in the request, then what the procedure sees in
the database. Each round has all its problems at once.

## Rules written twice

Rules marked *API and procedure* are written in C# and in SQL. The API gives a fast answer with all problems at once; the
procedure is the guarantee, because a request can bypass the page and two requests can race.

They cannot drift apart because the tests run each case against both: through the endpoint (`Features/`) and straight
against the procedure through `DbSession` (`Accounts/`, `Employees/`). Both must give the same number, or both accept.

## Codes

Every enum has its codes as constants in one static class of the API (`AccountStatus`, `AccountRole`), used by the
endpoints, the validation of query strings and the tests. A new enum gets its class next to them and a test that its codes
are the same as the check constraint in the database.

## What .NET does not contain

- sums and reports: they are views and table functions on the hours table, read through EF Core;
- who reports to whom, and whether a person has an assignment: read by the procedure that needs it;
- a model of the domain loaded, changed and saved: every write is one procedure call.
