--liquibase formatted sql

--changeset developer:app.employee_list runOnChange:true splitStatements:false
--comment: employees for reading, with the supervisor and the account

-- employed: the person works here today (no last day, or it is today or later; today in the company's time zone,
-- app.company_today). Ending employment blocks the account the day after the last day (docs/domain.md, Account).
CREATE OR ALTER VIEW app.employee_list
AS
SELECT
    e.id,
    e.name,
    e.supervisor_id,
    s.name AS supervisor_name,
    e.employed_from,
    e.employed_to,
    CAST(CASE WHEN e.employed_to IS NULL OR e.employed_to >= t.today THEN 1 ELSE 0 END AS bit)
        AS employed,
    a.id AS account_id,
    a.username,
    e.changed_at
FROM app.employees AS e
CROSS JOIN app.company_today() AS t
LEFT JOIN app.employees AS s ON s.id = e.supervisor_id
LEFT JOIN app.accounts AS a ON a.employee_id = e.id;
