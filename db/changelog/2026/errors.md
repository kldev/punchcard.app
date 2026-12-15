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
| 50001  | `app.accounts_create`, `app.accounts_create_test_users`, `app.employee_create`, `app.employee_rename`, `app.employee_employment_change`, `app.employee_supervisor_change`, `app.account_role_add`, `app.account_role_remove` | The user is not set. (`@user_id` is NULL) |
| 50002  | `audit.audit_trigger_create` | There is no such table.                           |
| 50003  | `audit.change_record`      | change_record is called only from audit triggers.   |
| 50004  | `app.accounts_create_test_users` | The count of test users is 1 to 99999.      |
| 50005  | `app.session_start` | A session needs an account and a key hash.            |
| 50006  | `app.sign_in_failed` | A failed sign-in needs an account, a number of attempts and a lock time. |
| 50007  | `audit.sign_in_log_add` | An attempt has an account unless the user is unknown, and a session only when signed in. |

## People and accounts (510xx)

| Number | Raised by         | Pointer       | Message                              | HTTP |
|--------|-------------------|---------------|--------------------------------------|------|
| 51050  | `app.accounts_create`; the API first (`Username`) | `#/username`  | A username has 3 to 32 characters: lower-case letters, digits, dot, dash and underscore. | 400  |
| 51051  | the API only (`PasswordRules`): the database never sees a password | `#/password` | A password has 6 to 128 characters (`Passwords__MinLength`). | 400 |
| 51052  | the API only (`PasswordRules`) | `#/password` | A password is not the username. | 400 |
| 51054  | `app.employee_create`, `app.employee_rename`, `app.employee_employment_change` | `#/name`, `#/employedFrom`, `#/employedTo` | A name has 1 to 100 characters; employment has a first day; its end is not before its start. | 400  |
| 51055  | `app.account_role_add`, `app.account_role_remove` | `#/role` | A role is employee, manager or owner. | 400  |
| 51056  | `app.account_role_remove` | `#/role` | Every account keeps the employee role. | 400  |
| 51057  | the API only (`PasswordRules`) | `#/password` | A password has at least one letter and one digit (`Passwords__RequireLetterAndDigit`). | 400 |

## Not allowed (513xx) and not found (514xx)

| Number | Raised by              | Message                          | HTTP |
|--------|------------------------|----------------------------------|------|
| 51300  | the API (`RequireRole`), before the handler | Your roles do not allow this. | 403 |
| 51303  | `app.account_role_add`, `app.account_role_remove` | Nobody changes their own roles.  | 403  |
| 51404  | `app.accounts_create`, `app.employee_rename`, `app.employee_employment_change`, `app.employee_supervisor_change`; the API (`GetEmployee`) | The employee does not exist.     | 404  |
| 51405  | `app.account_role_add`, `app.account_role_remove`; the API (`ListSignIns`) | The account does not exist.      | 404  |
| 51406  | `app.employee_create`, `app.employee_supervisor_change` | The supervisor does not exist.   | 404  |

## Conflicts (519xx)

| Number | Raised by         | Message                          | HTTP |
|--------|-------------------|----------------------------------|------|
| 51904  | `app.accounts_create` | This username is already taken.  | 409  |
| 51905  | `app.account_role_remove` | At least one active owner always remains. | 409  |
| 51910  | `app.accounts_create` | The employee has an account already. | 409  |
| 51911  | `app.employee_supervisor_change` | The supervisor is the employee or reports to them. | 409  |
