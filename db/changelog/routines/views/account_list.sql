--liquibase formatted sql

--changeset developer:app.account_list runOnChange:true splitStatements:false
--comment: accounts for reading, without the password hash

-- status is what the account may do today: 'blocked' also when the employee's employment ended (today in the company's
-- time zone, app.company_today), as sign-in and the session check see it. The system account has no employee.
CREATE OR ALTER VIEW app.account_list
AS
SELECT
    a.id,
    a.username,
    CASE WHEN e.employed_to < t.today THEN CAST('blocked' AS varchar(100)) ELSE a.status END AS status,
    a.must_change_password,
    a.failed_attempts,
    a.locked_until,
    a.last_sign_in_at,
    a.changed_at
FROM app.accounts AS a
CROSS JOIN app.company_today() AS t
LEFT JOIN app.employees AS e ON e.id = a.employee_id;
