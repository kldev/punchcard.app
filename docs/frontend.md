# The page: screens, endpoints and capabilities

The page (`web/`, how to run it in [web/README.md](../web/README.md)) follows the clickable design
`frontend-punchcard` (screenshots `docs/punchcard-screens/01..31.png` of the design repository). This file maps every
screen of the design to the endpoints that feed it and the capability that opens it, and lists what the API does not
give yet. Screenshots of this page: [docs/screens](screens/), saved by `yarn e2e`.

## Who sees what

The menu and every screen are decided by `capabilities` and `hasPeople` of `GET /api/auth/me`, never by roles
(`web/src/app/sections.ts`, the table of capabilities in [domain-library.md](domain-library.md)). A screen a person
may not open falls back to Today; the API refuses the same calls anyway (401/403).

| Screen | Address | Visible when |
|---|---|---|
| Today | `/` | always |
| My week | `/week` | `record_own_hours` |
| My months | `/months` | `record_own_hours` |
| Approvals | `/approvals` | `hasPeople` or `decide_without_supervisor` |
| Projects | `/projects` | `manage_projects` or `manage_assignments` |
| Reports | `/reports` | always (an employee reads only their own hours) |
| People and accounts | `/people` | `manage_people` or `manage_accounts` |
| Audit | `/audit` | `manage_accounts` |
| My account | `/account` | always (from the account menu, not the sidebar) |

Addresses are plain paths (History API, `web/src/app/router.ts`); the API answers `index.html` for each, so a copied
link and a refresh keep the screen. Without a session the address stays and opens after sign-in.

## Screens and endpoints

Done: sign-in, the temporary password, the shell (sidebar, top bar, account menu, narrow screen), an owner
acting as somebody (started from People, ended in the bar), My months (list, the month with its hours by week and conversation, Send with a comment, Take
back) and My week (the hours sheet: typing like a spreadsheet, Undo, Save all at once, conflicts with another tab,
closed cells, Send) and People and accounts (people with their accounts, a card to change the employee, roles,
block, a temporary password for a new account or a reset) and Approvals (the waiting months, a month read-only with the
entries saved since the return, Approve, Return with a comment, a comment only, several approved at once; Decided: the months approved or returned with who decided, filtered by status and
month, and an owner's Reopen of an approved month with a comment) and Projects (the list with hours and people today, a card to change and
start, hold or close a project, assignments added, ended or deleted) and Reports (all projects as a chart or a table, one project by person and week,
projects without people, the week of people, one's own months; each with its CSV file) and Today (this week by day and project, the last two months, what waits for a decision, one's
projects) and My account (who one is in the company, what one may do and why, the password, sessions and sign-ins) and Audit (every sign-in attempt, also of an unknown username, and every change
with who made it, the owner who acted as them and the fields an update changed; filters by result, account, table,
person and period, `?tab=changes`). Every screen of the design is built, and the notifications: a bell in the top bar with a drawer of what a person was
told (docs/domain-library.md, Notifications).

| Design screenshot | Screen | Endpoints | Missing in the API |
|---|---|---|---|
| 01 sign-in | Sign in | `POST /api/auth/sign-in`, `GET /api/auth/me` | - |
| 02 sign-in-locked | Locked account | `POST /api/auth/sign-in` | the API answers one 401 for every failure (by design: no hint which accounts exist), so the page cannot say "locked until 14:05"; it names the lock as a possible reason |
| 03 first-password | Set your own password | `PUT /api/auth/password` (`currentPassword`, `newPassword`) | the password policy (`Passwords:MinLength`, `RequireLetterAndDigit`) is configuration the page cannot read: the checklist gives hints, the API's refusal is shown as it comes |
| 04-08 week | My week | `GET`/`PUT /api/my/weeks/{day}` (hours and the note of a cell), `POST /api/my/months/{month}/send` | the project's dates and the employment period (the sheet closes cells by assignment, today's project status and the month; the API refuses the rest with 51006 or 51009 on save) |
| 09 my-months | My months | `GET /api/my/months` (list, filter by `status`), `GET /api/my/months/{month}`, `send`, `take-back`, `POST /api/my/months/{month}/comments` | - (hours by project and week of the month: `GET /api/reports/my-hours`) |
| 10 my-hours | Reports: my hours | `GET /api/reports/my-hours` | - |
| 11-12 approvals | Approvals | `GET /api/months` (waiting; `?status=approved&status=returned&month=` decided), `GET /api/months/{employeeId}/{month}`, `approve`, `return`, `reopen`, `POST /api/months/approve`, comments | the number a cell had before the return (`GetMonth` marks the entries saved since, not what they replaced); Decided shows an owner the returned months only of the people they decide about, so a month they reopen for somebody with a supervisor leaves their list |
| 13-14 projects | Projects | `GET`/`POST /api/projects`, `GET /api/projects/{code}`, `PUT .../name, dates, planned-hours, status`; `GET`/`POST /api/assignments`, `PUT /api/assignments/{id}/dates`, `DELETE /api/assignments/{id}` | - |
| 15-17 reports | Reports | `GET /api/reports/projects`, `projects/{code}`, `projects-without-people`, `week` (each also as CSV); a week or a whole month (the switch in the header, `?period=month&month=yyyy-MM`): the tab People has a column per day of a week, or per week of a month (17-report-month) | - (People shows each person's month of the period's last day: `monthStatus` of `GET /api/reports/week`) |
| 18-20 people | People and accounts | `GET /api/people` (50 at a time, the search in the API), `GET /api/people/summary`, `GET /api/employees/suggestions` (the supervisor field: the first 25, the rest by typing), `POST /api/employees`, `PUT /api/employees/{id}/name, employment, supervisor`; `GET`/`POST /api/accounts`, `PUT`/`DELETE /api/accounts/{id}/roles/{role}`, `PUT /api/accounts/{id}/status`, `PUT /api/accounts/{id}/password`, `POST /api/auth/act-as`; the person's assignments on the card (`manage_assignments`, 19-person-assignments): `GET /api/assignments?employeeId=`, `PUT /api/assignments/{id}/dates` (end today), `DELETE /api/assignments/{id}` (not started yet) | unlocking an account locked by wrong passwords without a new password: only the temporary password (`app.account_password_reset`) clears the lock, `status` does not, so the card offers "Unlock with a new password" |
| 21 audit | Audit | `GET /api/audit/sign-ins`, `GET /api/audit/changes`, `GET /api/accounts` (the account filter) | signing out (the end of a session is in `app.sessions`, not in the sign-in log, so the design's "Signed out" is left out); the values before and after a change (the list names the changed fields only); `audit.call_log` (the calls of procedures, also the refused ones) has no screen |
| 22 notifications | The bell in the top bar, a drawer | `GET /api/my/notifications`, `GET /api/my/notifications/unread` (every minute and on coming back to the tab), `PUT /api/my/notifications/{id}/read`, `PUT /api/my/notifications/read`, `DELETE /api/my/notifications/{id}`, `DELETE /api/my/notifications` | - (by design: no settings of what one is told, no e-mail; a locked account and a project without people tell nobody) |
| 23, 29-31 my account | My account | `GET /api/auth/me` (with `person`), `PUT /api/auth/password`, `GET`/`DELETE /api/my/sessions`, `GET /api/my/sign-ins`, `GET /api/my/assignments` | - |
| 24 account-menu | Account menu | `GET /api/auth/me` (`person.name`), `POST /api/auth/sign-out` | - |
| 25 week-narrow | Narrow screen | - | - |
| 26-28 today | Today | `GET /api/my/weeks/{day}`, `GET /api/my/months`, `GET /api/months`, `GET /api/my/assignments` | - (the menu counts the months waiting for the person and their returned months from the same lists) |

## Acting as somebody

An owner (`act_as_employee`) starts on the card of an account in People and accounts: Act as, a question that names
the person and says every change is recorded under both names, then `POST /api/auth/act-as`. The page reads every query
again and opens Today as that account, with its capabilities and menu. The button is not on one's own account, nor
while the session already acts as somebody. `actedBy` of `GET /api/auth/me` set: an amber bar over the page names both
accounts and has Stop acting (`DELETE /api/auth/act-as`), which brings the owner back.
