# Error numbers

Numbers a procedure raises, and what the API makes of them (`DbErrors`, `RefusedException`).

## Ranges

| Range         | Kind                                   | How it is raised                       | HTTP |
|---------------|----------------------------------------|----------------------------------------|------|
| 50000 – 50999 | programming error: a wrong call        | `THROW`                                | 500  |
| 51000 – 51299 | refusal: invalid data                  | `@problems` (JSON) or `THROW`          | 400  |
| 51300 – 51399 | refusal: not allowed                   | `THROW`                                | 403  |
| 51400 – 51499 | refusal: not found                     | `THROW`                                | 404  |
| 51900 – 51999 | refusal: conflict with the stored data | `THROW`                                | 409  |

`@problems` holds every problem found at once: `[{ "number": 51050, "pointer": "#/username", "detail": "..." }]`.
`pointer` is the JSON Pointer of the field in the request; a problem of the whole request has none.

## Programming errors (50xxx)

| Number | Raised by            | Message                                             |
|--------|----------------------|-----------------------------------------------------|
| 50001  | `app.accounts_create`, `app.employee_create`, `app.employee_rename`, `app.employee_employment_change`, `app.employee_supervisor_change`, `app.account_role_add`, `app.account_role_remove`, `app.account_status_change`, `app.account_password_reset`, `app.account_password_change`, `app.project_create`, `app.project_rename`, `app.project_dates_change`, `app.project_planned_hours_change`, `app.project_status_change`, `app.assignment_create`, `app.assignment_dates_change`, `app.assignment_delete`, `app.hours_week_save`, `app.session_act_as`, `app.session_act_end`, `app.month_act`, `app.month_comment_add` and the procedures of the month actions (`app.month_send`, ...) | The user is not set. (`@user_id` is NULL) |
| 50002  | `audit.audit_trigger_create` | There is no such table.                           |
| 50003  | `audit.change_record`      | change_record is called only from audit triggers.   |
| 50004  | not used any more (the test users of `app.accounts_create_test_users` are gone) | |
| 50005  | `app.session_start` | A session needs an account and a key hash.            |
| 50006  | `app.sign_in_failed` | A failed sign-in needs an account, a number of attempts and a lock time. |
| 50007  | `audit.sign_in_log_add` | An attempt has an account unless the user is unknown, and a session only when signed in. |
| 50008  | `app.account_password_reset`, `app.account_password_change` | A new password needs its hash. |
| 50009  | `app.month_act` | There is no such month action. |
| 50010  | `app.session_act_as`, `app.session_act_end` | Acting as somebody needs a session. |

## Hours (5100x)

Every problem of `app.hours_week_save` points at its cell, `#/cells/<index>` and the field. The API checks 51001–51004
first; the procedure checks them again.

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51001  | `app.hours_week_save`; the API first (`SaveWeek`) | `#/cells/<i>/hours` | Hours are from 0 to 24, in steps of 15 minutes. | 400 |
| 51002  | `app.hours_week_save`; the API first | `#/cells/<i>` | The cell is in the save more than once. | 400 |
| 51003  | `app.hours_week_save`; the API first | `#/cells/<i>/note` | A note has at most 500 characters. | 400 |
| 51004  | `app.hours_week_save`; the API first (`CompanyCalendar`) | `#/cells/<i>/day` | The day is in the future. | 400 |
| 51005  | `app.hours_week_save` | `#/cells/<i>` | You have no assignment to this project on this day. | 400 |
| 51006  | `app.hours_week_save` | `#/cells/<i>` | The project is not active. | 400 |
| 51007  | `app.hours_week_save` | `#/cells`, `#/cells/<i>/day` | A save has 1 to 200 cells, every day in the week. | 400 |
| 51008  | `app.hours_week_save` | `#/cells/<i>/hours` | All projects of the day would have more than 24 hours; the detail has the total saved now. | 400 |
| 51009  | `app.hours_week_save` | `#/cells/<i>/day` | You are not employed on this day. | 400 |

## Projects and assignments (5102x)

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51020  | `app.project_create`; the API first (`ProjectCode`) | `#/code` | A code is 2 to 20 upper-case letters, digits or dashes, and starts with a letter. | 400 |
| 51021  | `app.project_create`, `app.project_rename` | `#/name` | A name has 1 to 100 characters. | 400 |
| 51022  | `app.project_create`, `app.project_dates_change`; `app.assignment_create`, `app.assignment_dates_change` (`#/from`, `#/to`) | `#/startsOn`, `#/endsOn` | A project has a first day; its end is not before its start. | 400 |
| 51023  | `app.project_create`, `app.project_planned_hours_change`; the API first (`PlannedHours`) | `#/plannedHours` | Planned hours are more than 0, in steps of 15 minutes. | 400 |
| 51024  | `app.assignment_create`, `app.assignment_dates_change` (`app.assignment_problems`); `app.project_dates_change`, `app.employee_employment_change` for the assignments they would leave outside | `#/from`, `#/to`; `#/startsOn`, `#/endsOn`; `#/employedFrom`, `#/employedTo` | An assignment fits within the dates of the project and the employment. | 400 |
| 51025  | `app.assignment_create`, `app.assignment_dates_change` (`app.assignment_problems`) | `#/from` | Two assignments of one person to one project do not overlap; the answer names the first one in the way. | 400 |
| 51026  | `app.assignment_dates_change` | `#/from`, `#/to` | An assignment is not shortened past a day with hours; the detail lists the days. | 400 |
| 51027  | `app.assignment_delete` | | An assignment with hours is ended, not deleted. | 400 |
| 51028  | `app.project_status_change`; the API first (`ProjectStatus`) | `#/status` | A project status is planned, active, on_hold or closed. | 400 |

## Months and comments (5104x)

Every action on a month goes through `app.month_act`, called by the procedure of the action (`app.month_send`,
`app.month_take_back`, `app.month_approve`, `app.month_return`, `app.month_reopen`).
The API checks 51040, 51042 and 51044 first; the procedure checks them again.

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51040  | `app.month_act` (send); the API first (`SendMonth`) | | A month is sent on its last day or later (a day in Poland). | 400 |
| 51041  | `app.month_act` (send) | | A month is sent only with more than zero hours. | 400 |
| 51042  | `app.month_act` (return, reopen); the API first (`MonthComment`) | `#/comment` | Returning and reopening a month require a comment. | 400 |
| 51044  | `app.month_act`, `app.month_comment_add` (also an empty comment); the API first (`MonthComment`) | `#/comment` | A comment has 1 to 2000 characters. | 400 |

## People and accounts (510xx)

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51050  | `app.accounts_create`; the API first (`Username`) | `#/username`  | A username has 3 to 32 characters: lower-case letters, digits, dot, dash and underscore. | 400  |
| 51051  | the API only (`PasswordRules`): the database never sees a password | `#/password` | A password has 6 to 128 characters (`Passwords__MinLength`). | 400 |
| 51052  | the API only (`PasswordRules`) | `#/password` | A password is not the username. | 400 |
| 51053  | the API only (`ChangePassword`): the database never sees a password | `#/currentPassword` | The current password is wrong. | 400 |
| 51054  | `app.employee_create`, `app.employee_rename`, `app.employee_employment_change` | `#/name`, `#/employedFrom`, `#/employedTo` | A name has 1 to 100 characters; employment has a first day; its end is not before its start. | 400  |
| 51055  | `app.account_role_add`, `app.account_role_remove` | `#/role` | A role is employee, manager or owner. | 400  |
| 51056  | `app.account_role_remove` | `#/role` | Every account keeps the employee role. | 400  |
| 51057  | the API only (`PasswordRules`) | `#/password` | A password has at least one letter and one digit (`Passwords__RequireLetterAndDigit`). | 400 |
| 51058  | `app.account_status_change`; the API first (`AccountStatus`) | `#/status` | A status is active or blocked. | 400 |

## Reports (5106x)

Reports are reads: the API checks their rules.

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51060  | the API (`Period`: every report) | `#/from`, `#/to` | A period has a first and a last day, the last not before the first, at most 366 days. | 400 |
| 51301  | the API (`AllProjects`, `ProjectHours`, `ProjectsWithoutPeople`, `WeekHours`) | | Project reports are for a manager or an owner; the week report of other people also for their supervisor. | 403 |

## Not allowed (513xx) and not found (514xx)

| Number | Raised by              | Message                          | HTTP |
|--------|------------------------|----------------------------------|------|
| 51300  | the API (`RequireRole`), before the handler; `app.month_act` (reopen), `app.session_act_as` (not an owner) | Your roles do not allow this. | 403 |
| 51302  | `app.month_act` (approve, return, reopen); the API first (`ApproveMonth`, `ReturnMonth`, `ReopenMonth`) | Nobody decides about their own month. | 403 |
| 51303  | `app.account_role_add`, `app.account_role_remove`, `app.account_status_change` | Nobody changes their own roles, nor blocks or unblocks their own account. | 403  |
| 51304  | `app.month_act` (approve, return) | Only the current supervisor decides; an owner for people without one. | 403 |
| 51305  | `app.account_password_reset` | Nobody resets their own password; change it with the current one. | 403  |
| 51306  | the API (`RequireSignedIn`), before the handler | Change the temporary password first. | 403  |
| 51307  | `app.session_act_as` (`ActAs`) | Nobody acts as themself. | 403 |
| 51308  | the API only (`ChangePassword`) | Acting as somebody, nobody changes their password. | 403 |
| 51309  | the API only (`EndMySession`) | Acting as somebody, nobody ends sessions. | 403 |
| 51310  | the API only (`ReadNotifications`, `DeleteNotifications`) | Acting as somebody, nobody changes their notifications. | 403 |
| 51401  | `app.project_rename`, `app.project_dates_change`, `app.project_planned_hours_change`, `app.project_status_change`, `app.assignment_create`; the API (`GetProject`, and a route code no project can have) | The project does not exist. | 404  |
| 51402  | `app.assignment_dates_change`, `app.assignment_delete`; the API (`GetAssignment`) | The assignment does not exist. | 404  |
| 51403  | `app.month_act` (approve, return, reopen), `app.month_comment_add`, the API (`GetMonth`): a month without hours, or of a person one does not supervise without the manager or owner role | The month does not exist, or you may not see it. | 404  |
| 51404  | `app.accounts_create`, `app.assignment_create`, `app.hours_week_save`, `app.month_act`, `app.month_comment_add` (an account without an employee), `app.employee_rename`, `app.employee_employment_change`, `app.employee_supervisor_change`; the API (`GetEmployee`) | The employee does not exist.     | 404  |
| 51405  | `app.session_act_as`, `app.account_role_add`, `app.account_role_remove`, `app.account_status_change`, `app.account_password_reset`, `app.account_password_change`; the API (`ListSignIns`, `ResetPassword`, `ChangePassword`) | The account does not exist.      | 404  |
| 51406  | `app.employee_create`, `app.employee_supervisor_change` | The supervisor does not exist.   | 404  |
| 51407  | `app.session_end_own` (`EndMySession`) | The session does not exist.      | 404  |
| 51408  | `app.notification_read`, `app.notification_delete` | The notification does not exist. | 404  |

## Conflicts (519xx)

| Number | Raised by         | Message                          | HTTP |
|--------|-------------------|----------------------------------|------|
| 51901  | `app.hours_week_save` | The month is submitted or approved: its hours do not change. | 409  |
| 51902  | `app.month_act` | The action is not allowed in the current status of the month, or the month changed since it was read (its version). | 409  |
| 51903  | `app.project_status_change` | A project does not go from one status to the other (the flow in docs/domain-library.md). | 409  |
| 51904  | `app.accounts_create` | This username is already taken.  | 409  |
| 51905  | `app.account_role_remove`, `app.account_status_change` | At least one active owner always remains. | 409  |
| 51906  | `app.hours_week_save` | The cell was changed elsewhere since the page read it; the detail has the number saved now. | 409  |
| 51907  | `app.project_status_change` | The project has hours after its last day; the message lists the days. | 409  |
| 51908  | `app.project_create` | This project code is already taken. | 409  |
| 51910  | `app.accounts_create` | The employee has an account already. | 409  |
| 51911  | `app.employee_supervisor_change` | The supervisor is the employee or reports to them. | 409  |
| 51912  | `app.project_rename`, `app.project_dates_change`, `app.project_planned_hours_change`, `app.assignment_create`, `app.assignment_dates_change`, `app.assignment_delete` | A closed project does not change. | 409  |
| 51913  | `app.session_act_as` | The session is not the owner's, or it acts as somebody already: return to yourself first. | 409  |
