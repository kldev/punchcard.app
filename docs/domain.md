# Domain: people, projects and hours

The domain of [Punchcard](../README.md) with work recorded on projects. **Status: proposal.** It describes meaning, not
tables or types of a particular database. Items marked *proposal* were not asked for directly and can be dropped.

## In short

1. There are **employees** and **projects**. An employee signs in with a **username and password** and has one or more
   **roles**: employee, manager, owner.
2. An **assignment** puts an employee on a project from one date to another.
3. An employee records **only work on projects**, for themself, within their assignment, by typing **the total hours on a
   project on a day**. Saving a week writes the changed cells into one table with a single `MERGE`.
4. The system **adds up** the saved numbers: hours of a day, a week, a project, of all people together. Nobody types a sum.
5. At the end of a month the supervisor approves the hours or returns them with a comment.

```mermaid
erDiagram
    EMPLOYEE ||--o{ ASSIGNMENT : "is assigned by"
    PROJECT ||--o{ ASSIGNMENT : "is staffed by"
    EMPLOYEE ||--o{ HOURS_ENTRY : records
    PROJECT ||--o{ HOURS_ENTRY : "takes hours of"
    EMPLOYEE ||--o{ MONTH : "sends for approval"
    MONTH ||--o{ COMMENT : "is discussed in"
    ACCOUNT ||--o{ COMMENT : writes
    EMPLOYEE |o--o{ EMPLOYEE : supervises
    EMPLOYEE ||--o| ACCOUNT : "signs in with"
    ACCOUNT ||--|{ ACCOUNT_ROLE : has
    ACCOUNT ||--o{ SESSION : opens

    ACCOUNT {
        ident employeeId PK, FK
        text username UK
        text passwordHash
        enum status
        logical mustChangePassword
        number failedAttempts
        datetime lockedUntil
        datetime lastSignInAt
    }
    ACCOUNT_ROLE {
        ident employeeId PK, FK
        enum role PK
    }
    SESSION {
        ident id PK
        ident employeeId FK
        hash keyHash UK
        datetime startedAt
        datetime lastUsedAt
        datetime endedAt
    }
    EMPLOYEE {
        ident id PK
        text name
        ident supervisorId FK
        date employedFrom
        date employedTo
    }
    PROJECT {
        code code PK
        text name
        enum status
        date startsOn
        date endsOn
        hours plannedHours
    }
    ASSIGNMENT {
        ident id PK
        ident employeeId FK
        code projectCode FK
        date from
        date to
    }
    HOURS_ENTRY {
        ident employeeId PK, FK
        code projectCode PK, FK
        date day PK
        hours hours
        text note
        version rowVersion
        datetime changedAt
    }
    MONTH {
        ident employeeId PK, FK
        date month PK
        enum status
        version rowVersion
        datetime statusChangedAt
        datetime returnedAt
    }
    COMMENT {
        ident id PK
        ident employeeId FK
        date month FK
        ident authorAccountId FK
        enum action
        text content
        datetime createdAt
    }
```

## Entities

Each object below has a table of its fields. The types are logical, not those of a particular database:

| Type | Means |
|---|---|
| `ident` | an identifier given by the system; never shown as a meaningful number |
| `code` | a short text identifier typed by a person, such as `PRJ-07` |
| `text` | text; the length is in the rules of [domain-library.md](domain-library.md#rules) |
| `enum` | one of the codes listed in [domain-library.md](domain-library.md#values-of-enums) |
| `date` | a day without time |
| `datetime` | a moment in time, in UTC |
| `hours` | a number of hours in steps of 15 minutes, kept as whole minutes |
| `number` | a whole number |
| `logical` | yes or no |
| `version` | a value that changes with every save of the row; used to refuse a save based on an old read |
| `hash` | a one-way hash; the original value is never kept |

*Required* says whether the field always has a value. Every object a person changes also keeps who changed it last and
when (`changedBy`, `changedAt`) for the audit; these are not repeated in the tables.

### Employee

A person who works in the company. A user of the system is always an employee: there are no accounts without a person.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `id` | ident | yes | the employee |
| `name` | text | yes | the name shown in sheets and reports; 1 to 100 characters |
| `supervisorId` | ident → Employee | no | who approves their months; empty only for people at the top |
| `employedFrom` | date | yes | the first day of employment; hours cannot be recorded before it |
| `employedTo` | date | no | the last day of employment; empty while the person works here |

- `supervisorId` is the person who approves their hours. One person at the top has none.
- Employment has a start and possibly an end. Nothing is ever deleted: the hours of a former employee stay in the project.

### Account

How an employee signs in. **One employee has at most one account**, and every account belongs to an employee.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `employeeId` | ident → Employee | yes | the person the account belongs to; also the key, so one person has one account at most |
| `username` | text | yes | chosen by the owner, 3 to 32 characters, kept in lower case; unique without regard to letter case: `Ada` and `ada` are the same |
| `passwordHash` | hash | yes | the password is never stored, only its hash made with a slow algorithm meant for passwords |
| `status` | enum | yes | `active` or `blocked`; a blocked account cannot sign in and its sessions end |
| `mustChangePassword` | logical | yes | set when the owner gives a temporary password, with a new account or a reset; the first sign-in asks for a new one |
| `failedAttempts` | number | yes | wrong passwords in a row since the last good one; 0 after a good one |
| `lockedUntil` | datetime | no | after 5 wrong passwords in a row, signing in waits until this moment (15 minutes) |
| `lastSignInAt` | datetime | no | the last successful sign-in; shown to the owner, so unused accounts are visible |

- An employee **without an account** is possible: somebody whose hours are not recorded by themself, or who has not started
  yet. Such a person cannot record hours, because nobody records hours for another.
- An employee is added first, and the account is created for them afterwards. One technical account, `system`, has no
  employee: it runs the seed and is never used to sign in by a person.
- **Ending employment blocks the account** on the day after the last day. The account and its history stay.
- A forgotten password is reset by an owner, who gives a temporary one. There is no email in this system.
- The rules for a password: at least 6 characters with at least one letter and one digit, not the same as the username.
  Nothing more, because complicated rules make people write passwords down. The length and the letter-and-digit rule are
  settings (`Passwords__MinLength`, `Passwords__RequireLetterAndDigit`), so a real installation can ask for more.

### Roles

An account has **one or more** roles. `employee` every account has; the others are added. Each role of an account is one
**account role**:

| Field | Type | Required | Meaning |
|---|---|---|---|
| `employeeId` | ident → Account | yes | the account that has the role |
| `role` | enum | yes | `employee`, `manager` or `owner`; one account has each role at most once |

| Role | For whom | Adds |
|---|---|---|
| `employee` | everyone | own hours, own months, own report, conversation about own months |
| `manager` | people who run projects | projects and assignments, all hours for reading, project reports |
| `owner` | people who run the company | employees, accounts and roles, everything a manager can, approving months of people without a supervisor |

- **Supervisor is not a role.** It follows from who reports to whom: Ben approves Cleo's and Dan's hours because they
  report to him, whatever his roles are.
- At least one active owner always exists. The last one cannot be blocked or lose the role, and nobody can block their own
  account or remove their own owner role.
- A change of roles works on the next request, without signing in again.

### Session

One signed-in browser. It ends when the person signs out, after 8 hours, after 30 minutes without activity, or when the
account is blocked or the password changed. The cookie holds only a random key, and the database keeps only its hash.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `id` | ident | yes | the session |
| `employeeId` | ident → Account | yes | whose session it is |
| `keyHash` | hash | yes | the hash of the random key in the cookie; unique, so a copy of the database signs nobody in |
| `startedAt` | datetime | yes | the sign-in; the session ends 8 hours later |
| `lastUsedAt` | datetime | yes | the last request; the session ends after 30 minutes without one |
| `endedAt` | datetime | no | sign-out, blocking or a new password; empty while the session may be used |

Sessions are not audited: `lastUsedAt` moves with every minute of use.

Signing in, failed attempts, signing out, blocking, resetting passwords and changing roles are recorded with time, account
and who did it. The password is never recorded, not even a wrong one.

### Project

Something hours are recorded on. **A project may have nobody assigned**; that is a normal state and not a mistake.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `code` | code | yes | the key, such as `PRJ-07`: 2 to 20 upper-case letters, digits or dashes, starting with a letter; unique |
| `name` | text | yes | what people see in the sheet and reports; 1 to 100 characters |
| `status` | enum | yes | `planned`, `active`, `on_hold` or `closed`; see the table below |
| `startsOn` | date | yes | the first day of the project; assignments cannot start before it |
| `endsOn` | date | no | the last day; empty while the end is open; not before `startsOn` |
| `plannedHours` | hours | no | *(proposal)* how many hours it should take; more than 0 when given |

| Status | Means | People can be assigned | Hours can be recorded |
|---|---|---|---|
| `Planned` | will start later | yes, from its start date | no |
| `Active` | work is going on | yes | **yes** |
| `On hold` | stopped for some time | yes, for planning | no |
| `Closed` | finished; final | no | no |

- The end date may be open.
- `Closed` is final: a closed project changes neither its status nor its name, dates or planned hours, so reports of
  past periods stay as they were. The code never changes.
- `plannedHours` *(proposal)*: how many hours it should take, to compare with how many it took.
- Work that is nobody's project, such as meetings or training, is recorded on a permanent project **Internal work**.
  Every working hour therefore has a project, and the sum of projects equals the sum of people.

### Assignment

Says **who may record hours on what, and when**.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `id` | ident | yes | the assignment; one person can have several on one project, one after another |
| `employeeId` | ident → Employee | yes | who is assigned |
| `projectCode` | code → Project | yes | to which project |
| `from` | date | yes | the first day hours can be recorded; within the project and the employment |
| `to` | date | no | the last day, which counts; empty while open; not before `from` |

- It has a first day and a last day; both days count. The last day may be open.
- It must fit within the dates of the project and the employment. An open assignment does not fit a project or an
  employment that ends. New dates of a project or an employment that would leave an assignment outside are refused:
  the assignment is changed first.
- A closed project keeps its assignments as they were: they are not added, changed or deleted.
- A person can have several projects at once, and can return to a project: that is a second assignment.
- Two assignments of one person to one project cannot overlap.
- It does not say how many hours to work. That would be planning of capacity, which is out of scope.

### Hours entry

**The total hours** a person worked on a project on a day, as they typed it. It is **the only source of all sums**.

| Field | Type | Required | Meaning |
|---|---|---|---|
| `employeeId` | ident → Employee | yes | who worked; part of the key; always the signed-in person |
| `projectCode` | code → Project | yes | on what; part of the key |
| `day` | date | yes | on which day; part of the key; not in the future |
| `hours` | hours | yes | the total for that project and day, more than 0 and at most 24, in steps of 15 minutes, kept as whole minutes |
| `note` | text | no | what was done; at most 500 characters |
| `rowVersion` | version | yes | changes with every save of the cell; the page sends it back, so a cell changed in another tab is not overwritten |
| `changedAt` | datetime | yes | when the cell was last saved, which is not the same as `day` |

- **One entry per person, project and day.** Typing 6 where there was 8 changes the entry to 6.
- **Zero clears a cell**: the entry is removed. An entry with zero hours never exists.
- Moving hours to another project is two changes in one save: lower here, higher there.
- Only work is recorded. There are no absences, days off or plans: **an empty cell means no work**.
- Earlier numbers are not kept. The month status and its comments say what was approved and when.

### Month and comment

- **Month** is the approval of one person's hours: `Draft` → `Submitted` → `Approved` or `Returned`. It covers **all
  projects** of the person at once. It starts with the first line of that month.
- **Comment** belongs to a month and comes with an action, written with the status in one transaction. Returning and
  reopening require one, the other actions do not. Its author is an account. A comment may also come alone, without
  an action, in any status: a question of the supervisor, an answer of the person. The person writes one on their own
  month, and whoever may read a month on it (`POST /api/my/months/{month}/comments`,
  `POST /api/months/{employeeId}/{month}/comments`).
- After a return the supervisor sees exactly the lines written since then, so they do not check the whole month again.
- **Who decides** is the current supervisor of the person, or an owner for people without one; a new supervisor takes
  over the months sent before. Who **reads** a month of another person: the current supervisor, a manager and an owner;
  to anybody else, a former supervisor too, the month does not exist (51403).
- An owner without a supervisor is decided by another owner. If there is no other owner, the month waits in
  `submitted`.

**Month**

| Field | Type | Required | Meaning |
|---|---|---|---|
| `employeeId` | ident → Employee | yes | whose hours; part of the key |
| `month` | date | yes | the first day of the month; part of the key |
| `status` | enum | yes | `draft`, `submitted`, `approved` or `returned` |
| `rowVersion` | version | yes | changes with every action; an action based on an old read is refused (51902) |
| `statusChangedAt` | datetime | yes | the last action |
| `returnedAt` | datetime | no | the last return or reopening; hours entries changed after it are those with a later `changedAt`, marked for the supervisor |

**Comment**

| Field | Type | Required | Meaning |
|---|---|---|---|
| `id` | ident | yes | the comment |
| `employeeId`, `month` | → Month | yes | the month it belongs to |
| `authorAccountId` | ident → Account | yes | who wrote it: the account of the person or of the one who decides, as `changedBy` everywhere |
| `action` | enum | no | the month action it came with (`send`, `approve`, `return`, …); empty for a comment without an action |
| `content` | text | yes | 1 to 2 000 characters |
| `createdAt` | datetime | yes | when it was written; comments are shown in this order and never changed |

## What the system calculates

| Number | How | Example |
|---|---|---|
| Hours of a day on a project | the saved number for that person, project and day | Cleo, PRJ-07, 9 October: 6 |
| Hours of a person in a week | sum of their hours, Monday to Sunday | Ben, week 41: 40 |
| Hours of a person on a project in a week | as above, for one project | Ben on PRJ-02, week 41: 24 |
| **Hours of a project** | sum of hours of **all people** | PRJ-02: 94 |
| Used part of the plan *(proposal)* | hours of the project ÷ planned hours | PRJ-06: 57% |

**Sums are never stored.** They are always calculated from the hours entries, so they cannot be out of date. With six people this
is a few thousand entries a year.

**A week may belong to two months.** Week 40 is 28 September to 4 October. Every line has the day of the work, so the weekly sum is right
whatever the month, while approval goes month by month. Hours on PRJ-01:

| Days | Hours |
|---|---|
| 28 to 30 September | 36 |
| 1 to 4 October | 8 |
| **Week 40** | 44 |

## Rules

**Recording hours**

1. Only for oneself. The person comes from the login and is never chosen.
2. Only work on a project. The day is within an assignment to that project, and the project is active.
3. The day is not in the future.
4. Hours are from 0 to 24 in steps of 15 minutes. All projects of one day together are at most 24 hours; above 12 the
   supervisor sees a mark (`longDays`: their number in the list of months, the days in a month).
5. The month is in `Draft` or `Returned`. Hours of a sent or approved month cannot change.
6. A cell that has not changed writes nothing. Saving the same week twice changes nothing.
7. If the same cell was changed somewhere else after the page read it, for example in another tab, the save is refused
   and the person sees both numbers. Nothing is overwritten silently.

**Changing an assignment or a project**

8. An assignment cannot be shortened past days that still have hours. A cell cleared to zero is gone and is not in the way.
9. An assignment with lines is not deleted; it is ended. Without lines it can be deleted.
10. Closing a project ends its assignments on the project's last day. A project without a last day gets one: the day it
    is closed (or its first day, if that is later). Assignments that would start after the last day are removed. Closing
    is refused when there are hours after that day.
11. A project with lines is never deleted.

**Reports**

12. Hours of every status count, and the report shows separately how many are **approved** and how many are **not yet**.
    Without this, the number for a project would change after approval and nobody would know why.
13. **Projects without people and without hours are in the report, with zero.**

## Example: 6 people, 20 projects

The company started using the system on Monday 28 September 2026. The state is as of Sunday 11 October 2026. All names are
made up.

### People

| Id | Name | Supervisor | Username | Roles |
|---|---|---|---|---|
| EMP-1 | Ada | none | ada | employee, owner |
| EMP-2 | Ben | EMP-1 | ben | employee, manager |
| EMP-3 | Cleo | EMP-2 | cleo | employee |
| EMP-4 | Dan | EMP-2 | dan | employee |
| EMP-5 | Eva | EMP-1 | eva | employee, owner |
| EMP-6 | Finn | EMP-1 | finn | employee |

- Ben is a manager, and a supervisor only because Cleo and Dan report to him.
- Ada has no supervisor. Her months are approved by Eva, the other owner. Two owners mean the company never depends on one
  account.
- Passwords are not part of the example. Demo data gives every account a temporary password that must be changed.

### Projects

| Code | Name | Status | From | To | Planned hours | Who is on it now |
|---|---|---|---|---|---|---|
| PRJ-01 | Webshop rebuild | Active | 2026-08-03 | 2026-12-18 | 600 | Ada, Ben |
| PRJ-02 | Mobile app | Active | 2026-09-01 | 2027-03-31 | 900 | Ben, Dan |
| PRJ-03 | Invoice archive | Active | 2026-09-14 | 2026-10-30 | 80 | **nobody** |
| PRJ-04 | Customer portal | Active | 2026-09-01 | 2026-11-30 | 120 | Dan |
| PRJ-05 | Recruitment site | Active | 2026-09-21 | 2026-11-13 | 160 | Eva |
| PRJ-06 | Data cleanup | Active | 2026-09-28 | 2026-10-23 | 70 | Finn |
| PRJ-07 | Warehouse labels | Active | 2026-10-07 | 2026-11-06 | 120 | Cleo |
| PRJ-08 | Loyalty programme | Planned | 2026-11-02 | 2027-02-26 | 400 | **nobody** |
| PRJ-09 | Supplier portal | Planned | 2026-11-16 | 2027-04-30 | 700 | **nobody** |
| PRJ-10 | Price import | Planned | 2026-12-01 | 2026-12-18 | 60 | **nobody** |
| PRJ-11 | New reports | Planned | 2027-01-04 | 2027-02-26 | 200 | **nobody** |
| PRJ-12 | Chat for customers | Planned | 2027-01-11 | open | not set | **nobody** |
| PRJ-13 | Server move | Active | 2026-10-05 | 2026-10-30 | 90 | **nobody** |
| PRJ-14 | Accessibility review | Active | 2026-10-01 | 2026-11-27 | 50 | **nobody** |
| PRJ-15 | Voice ordering | On hold | 2026-06-01 | open | 300 | **nobody** |
| PRJ-16 | Franchise site | On hold | 2026-07-06 | open | 250 | **nobody** |
| PRJ-17 | Old shop support | Closed | 2025-01-02 | 2026-08-31 | not set | **nobody** |
| PRJ-18 | Trade fair app | Closed | 2026-03-02 | 2026-05-29 | 150 | **nobody** |
| PRJ-19 | Newsletter | Closed | 2026-04-01 | 2026-06-30 | 40 | **nobody** |
| PRJ-20 | Internal work | Active | 2026-01-01 | open | not set | Ada, Eva |

**13 of 20 projects have nobody now:** 5 planned, 2 on hold, 3 closed, and 3 active. Only the active ones need
attention: PRJ-13 and PRJ-14 never had anyone, and PRJ-03 lost its only person on 6 October.

### Assignments

| Id | Employee | Project | From | To |
|---|---|---|---|---|
| ASG-01 | EMP-1 Ada | PRJ-01 | 2026-09-28 | 2026-12-18 |
| ASG-02 | EMP-1 Ada | PRJ-20 | 2026-09-28 | open |
| ASG-03 | EMP-2 Ben | PRJ-01 | 2026-09-28 | 2026-10-30 |
| ASG-04 | EMP-2 Ben | PRJ-02 | 2026-09-28 | 2027-03-31 |
| ASG-05 | EMP-3 Cleo | PRJ-03 | 2026-09-28 | 2026-10-06 |
| ASG-06 | EMP-3 Cleo | PRJ-07 | 2026-10-07 | 2026-11-06 |
| ASG-07 | EMP-4 Dan | PRJ-02 | 2026-09-28 | 2027-03-31 |
| ASG-08 | EMP-4 Dan | PRJ-04 | 2026-09-28 | 2026-11-30 |
| ASG-09 | EMP-5 Eva | PRJ-05 | 2026-09-28 | 2026-11-13 |
| ASG-10 | EMP-5 Eva | PRJ-20 | 2026-09-28 | open |
| ASG-11 | EMP-6 Finn | PRJ-06 | 2026-09-28 | 2026-10-23 |

- ASG-05 and ASG-06: Cleo changes project in the middle of a week. On 6 October she can record hours on PRJ-03 and on
  7 October no longer.
- ASG-02 and ASG-10: internal work has no end.

### Hours in week 41 (5 to 11 October)

| Person | Project | Mon 5 | Tue 6 | Wed 7 | Thu 8 | Fri 9 | Week |
|---|---|---|---|---|---|---|---|
| Ada | PRJ-01 Webshop rebuild | 4 | 4 | 4 | 4 | 4 | **20** |
| Ada | PRJ-20 Internal work | 4 | 4 | 4 | 4 | 4 | **20** |
| Ben | PRJ-01 Webshop rebuild | 8 | 8 |  |  |  | **16** |
| Ben | PRJ-02 Mobile app |  |  | 8 | 8 | 8 | **24** |
| Cleo | PRJ-03 Invoice archive | 8 | 8 |  |  |  | **16** |
| Cleo | PRJ-07 Warehouse labels |  |  | 8 | 8 | 6 | **22** |
| Dan | PRJ-02 Mobile app | 6 | 6 | 6 | 6 |  | **24** |
| Dan | PRJ-04 Customer portal | 2 | 2 | 2 | 2 |  | **8** |
| Eva | PRJ-05 Recruitment site | 4 | 4 | 4 | 4 | 4 | **20** |
| Eva | PRJ-20 Internal work | 4 | 4 | 4 | 4 | 4 | **20** |
| Finn | PRJ-06 Data cleanup | 4 | 4 | 4 | 4 | 4 | **20** |
| **All** | | **44** | **44** | **44** | **44** | **34** | **210** |

Dan did not work on Friday, so his Friday has no lines. Nothing else is needed: there are no absences.

### Saves behind some of these numbers

Each save sends only the changed cells; one `MERGE` adds, changes or removes the entries.

| Save | Time | Person | Cells sent | What `MERGE` does |
|---|---|---|---|---|
| SAV-101 | 2026-10-07 17:20 | EMP-2 Ben | PRJ-01 Wed 7 = 8 | adds PRJ-01 Wed 7 |
| SAV-102 | 2026-10-07 17:22 | EMP-2 Ben | PRJ-01 Wed 7 = 0 · PRJ-02 Wed 7 = 8 | removes PRJ-01 Wed 7 · adds PRJ-02 Wed 7 |
| SAV-103 | 2026-10-08 16:30 | EMP-4 Dan | PRJ-02 Thu 8 = 8 | adds PRJ-02 Thu 8 |
| SAV-104 | 2026-10-08 17:10 | EMP-4 Dan | PRJ-02 Thu 8 = 6 · PRJ-04 Thu 8 = 2 | changes PRJ-02 Thu 8 · adds PRJ-04 Thu 8 |
| SAV-105 | 2026-10-09 15:10 | EMP-3 Cleo | PRJ-07 Fri 9 = 8 | adds PRJ-07 Fri 9 |
| SAV-106 | 2026-10-09 16:45 | EMP-3 Cleo | PRJ-07 Fri 9 = 6 | changes PRJ-07 Fri 9 |
| SAV-107 | 2026-10-09 16:46 | EMP-3 Cleo | PRJ-07 Fri 9 = 6 | nothing: the number is the same |

- **Ben, 7 October:** typed 8 on the wrong project and corrected it at once. PRJ-01 has no entry for that day.
- **Dan, 8 October:** moved 2 hours from the mobile app to the portal in one save.
- **Cleo, 9 October:** changed 8 to 6 because she left early, then pressed Save again, which wrote nothing.

### Report: hours of projects

28 September to 11 October, all people together:

| Project | Week 40 | Week 41 | Total | Who | Planned | Used |
|---|---|---|---|---|---|---|
| PRJ-01 Webshop rebuild | 44 | 36 | **80** | Ada 40, Ben 40 | 600 | 13% |
| PRJ-02 Mobile app | 46 | 48 | **94** | Ben 40, Dan 54 | 900 | 10% |
| PRJ-03 Invoice archive | 40 | 16 | **56** | Cleo 56 | 80 | 70% |
| PRJ-04 Customer portal | 10 | 8 | **18** | Dan 18 | 120 | 15% |
| PRJ-05 Recruitment site | 20 | 20 | **40** | Eva 40 | 160 | 25% |
| PRJ-06 Data cleanup | 20 | 20 | **40** | Finn 40 | 70 | 57% |
| PRJ-07 Warehouse labels | 0 | 22 | **22** | Cleo 22 | 120 | 18% |
| PRJ-20 Internal work | 40 | 40 | **80** | Ada 40, Eva 40 | not set |  |
| **All projects** | **220** | **210** | **430** | | | |

The other 12 projects have 0 hours and are listed below in the report, with those that need people first.

### Report: people in week 41

| Person | Hours | Projects |
|---|---|---|
| Ada | 40 | PRJ-01 20, PRJ-20 20 |
| Ben | 40 | PRJ-01 16, PRJ-02 24 |
| Cleo | 38 | PRJ-03 16, PRJ-07 22 |
| Dan | 32 | PRJ-02 24, PRJ-04 8 |
| Eva | 40 | PRJ-05 20, PRJ-20 20 |
| Finn | 20 | PRJ-06 20 |

The report shows what was worked. It does not say what is missing, because the system does not know plans or days off.

## Reports

| Report | Question | Shows | For |
|---|---|---|---|
| **Project hours** | how much work did a project take? | total, by person, by week; approved and not yet; used part of the plan | manager, owner |
| **All projects** | where did our time go? | every project with its hours in a chosen period, also zeros | manager, owner |
| **Projects without people** | what is nobody doing? | active first, then planned; since when; the last person | manager, owner |
| **Week** | who worked on what? | people and projects in rows, days in columns | manager, owner; a supervisor for their people |
| **My hours** | what did I do? | own hours by project and week | everyone, only own |

Each report takes a period: week, month or any dates. Each can be downloaded as a CSV file.

What the reports count:

- **Hours** are those whose day is in the period, of every status; approved are those of an approved month.
- **All projects** lists every project that runs on a day of the period, or has hours in it.
- **Used part of the plan** is the hours of the period ÷ the planned hours, whole percent.
- **Projects without people** are active and planned projects of the period that nobody is assigned to on any day of
  it. *Since when* is the day after the last assignment ended, or the start of the project; *the last person* is the
  one on that assignment.
- **Week** shows a supervisor only the people who report to them now. Their own hours are in **My hours**.

> **A trap:** an employee sees only their own hours. If the project report were limited to what a person may see, an
> employee would get a sum of only their own hours looking like the sum of the whole project. Project reports are therefore only for people who see
> everyone's hours, and the others get **My hours**.

## Who may do what

| | Employee | Supervisor | Manager | Owner |
|---|---|---|---|---|
| Own hours and months | record, send | record, send | record, send | record, send |
| Hours of others | | read, approve or return: their people | read all | read all; approve for people without a supervisor; reopen an approved month |
| Projects and assignments | see own | see those of their people | **create, change, close** | create, change, close |
| Project reports | | | yes | yes |
| Employees, accounts and roles | own account: change password | | read employees | **create, change, block, reset passwords** |

"Supervisor" is a column because it matters, not because it is a role: it comes from the line of reporting.

Nobody records hours for another person, nobody approves their own month, and nobody changes their own roles. The
one exception to the first: an owner may act as another account (`act_as_employee`), for example to fill in and send
the month of somebody who left before its end. The owner then has exactly that account's roles, never their own, and
the audit records every change with the owner as `acted_by`. The person sees nothing new.

## Screen for recording

The sheet has **one row for each project** the person is assigned to and **a column for each day**, with sums for each day
and the week. A person types the total hours into a cell, like in a spreadsheet. Days outside the assignment are grey.

```text
 Cleo · week 41 · October 2026 · Draft               1 change   [Undo]  [Save]
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| Project                   | Mon 5 | Tue 6 | Wed 7 | Thu 8 | Fri 9 | Sat10 | Sun11 |  Week  |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| PRJ-03 Invoice archive    |  8:00 |  8:00 | ///// | ///// | ///// | ///// | ///// |  16:00 |
| PRJ-07 Warehouse labels   | ///// | ///// |  8:00 |  8:00 | [6:00]|       |       |  22:00 |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
| Together                  |  8:00 |  8:00 |  8:00 |  8:00 |  6:00 |       |       |  38:00 |
+---------------------------+-------+-------+-------+-------+-------+-------+-------+--------+
```

- **Save** writes all changed cells of the week at once. Unchanged cells write nothing.
- A changed cell is marked until it is saved; leaving the page with unsaved changes asks first.
- Deleting the number or typing 0 clears the cell.

The screen is described in [hours-sheet.md](hours-sheet.md), and how hours are written in
[recording-hours.md](recording-hours.md). Requirements, rule numbers and enum values are in [domain-library.md](domain-library.md).

## Assumptions

- An hour belongs to one project. It is not shared between projects.
- Hours are whole quarters. There is no start and end of work during the day.
- Only work on projects is recorded. Leave, sickness and days off are outside the system.
- One company, one time zone (Poland, with summer time), weeks from Monday to Sunday, numbered as in ISO 8601. Every
  "today" of the system, such as the end of employment, is a day in Poland (`app.company_today()`), not in UTC.
- The system counts hours, not money. There are no rates and no cost of a project.

## Open questions

1. Who assigns people: one manager for all projects, as planned, or a separate lead for each project?
2. Should the assignment say how many hours a week are expected? Then a report could show who has too much or too little.
3. Does the lead of a project also approve its hours, or is one approval by the supervisor enough?
4. Do projects belong to clients, and should reports add up hours by client?

Closed:

- *Who approves the months of the only owner without a supervisor?* Another owner. Without one, the month waits in
  `submitted`; nothing is approved automatically.
