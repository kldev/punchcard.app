--liquibase formatted sql

--changeset developer:app.people_list runOnChange:true splitStatements:false
--comment: People of the company with their account, for the People screen

CREATE OR ALTER VIEW app.people_list
AS
-- An employee with their account, if any (the system account has no employee and is not here). needs_attention: works
-- here today and cannot sign in as usual: no account, a temporary password, or locked by wrong passwords now.
SELECT
    e.id,
    e.name,
    e.supervisor_id,
    e.supervisor_name,
    e.employed_from,
    e.employed_to,
    e.employed,
    a.id AS account_id,
    a.username,
    a.status AS account_status,
    a.must_change_password,
    a.failed_attempts,
    a.locked_until,
    a.last_sign_in_at,
    a.roles,
    CAST(
        CASE
            WHEN e.employed = 1 AND (a.id IS NULL OR a.must_change_password = 1 OR a.locked_until > SYSUTCDATETIME()) THEN 1
            ELSE 0
        END AS bit
    ) AS needs_attention
FROM app.employee_list AS e
LEFT JOIN app.account_list AS a ON a.employee_id = e.id;
