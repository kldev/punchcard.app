--liquibase formatted sql

--changeset developer:app.account_list runOnChange:true splitStatements:false
--comment: accounts for reading, without the password hash

-- status is what the account may do today: 'blocked' also when the employee's employment ended (today in the company's
-- time zone, app.company_today), as sign-in and the session check see it. The system account has no employee.
-- roles: the account's role codes joined by a comma, in the order employee, manager, owner.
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
    a.changed_at,
    a.employee_id,
    (
        SELECT STRING_AGG(r.role, ',') WITHIN GROUP (ORDER BY CASE r.role WHEN 'employee' THEN 1 WHEN 'manager' THEN 2 ELSE 3 END)
        FROM app.account_roles AS r
        WHERE r.account_id = a.id
    ) AS roles
FROM app.accounts AS a
CROSS JOIN app.company_today() AS t
LEFT JOIN app.employees AS e ON e.id = a.employee_id;
