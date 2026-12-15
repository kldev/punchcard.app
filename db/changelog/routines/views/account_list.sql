--liquibase formatted sql

--changeset developer:app.account_list runOnChange:true splitStatements:false
--comment: accounts for reading, without the password hash

-- status is what the account may do today: 'blocked' also when the employee's employment ended (the UTC date), as
-- sign-in and the session check see it (changesets 20261215-04 and 05). The system account has no employee.
CREATE OR ALTER VIEW app.account_list
AS
SELECT
    a.id,
    a.username,
    CASE
        WHEN e.employed_to < CAST(SYSUTCDATETIME() AS date) THEN CAST('blocked' AS varchar(100))
        ELSE a.status
    END AS status,
    a.failed_attempts,
    a.locked_until,
    a.last_sign_in_at,
    a.changed_at
FROM app.accounts AS a
LEFT JOIN app.employees AS e ON e.id = a.employee_id;
