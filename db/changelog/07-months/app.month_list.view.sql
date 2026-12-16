--liquibase formatted sql

--changeset developer:app.month_list runOnChange:true splitStatements:false
--comment: months of hours with the person, their supervisor and the hours

-- A month that is not here has no entries yet and counts as draft. account_id: the account of the person, so a person
-- reads their own months; supervisor_id: who decides about them now (docs/domain.md, Month and comment). minutes: all
-- hours of the month, every project; never stored. returned_at: hours entries changed after it are new to the
-- supervisor. long_days: days above 12 hours of all projects (docs/domain.md, rule 4), marked for the supervisor;
-- the same 12 as CellHours.LongDayMinutes in the API.
-- status_changed_by: the account that took the last action (app.month_act is the only one that writes changed_by after
-- the month is made), so for an approved or returned month who decided or reopened it; its name is the employee's, or the
-- username for an account without one.
CREATE OR ALTER VIEW app.month_list
AS
SELECT
    m.id,
    m.employee_id,
    e.name AS employee_name,
    e.supervisor_id,
    acc.id AS account_id,
    m.month,
    m.status,
    m.row_version,
    m.status_changed_at,
    m.changed_by AS status_changed_by,
    COALESCE(ce.name, cb.username) AS status_changed_by_name,
    m.returned_at,
    ISNULL((
        SELECT SUM(h.minutes)
        FROM app.hours_entries AS h
        WHERE h.employee_id = m.employee_id AND h.day >= m.month AND h.day < DATEADD(month, 1, m.month)
    ), 0) AS minutes,
    (
        SELECT COUNT(*)
        FROM (
            SELECT h.day
            FROM app.hours_entries AS h
            WHERE h.employee_id = m.employee_id AND h.day >= m.month AND h.day < DATEADD(month, 1, m.month)
            GROUP BY h.day
            HAVING SUM(h.minutes) > 12 * 60
        ) AS d
    ) AS long_days
FROM app.months AS m
JOIN app.employees AS e ON e.id = m.employee_id
LEFT JOIN app.accounts AS acc ON acc.employee_id = m.employee_id
LEFT JOIN app.accounts AS cb ON cb.id = m.changed_by
LEFT JOIN app.employees AS ce ON ce.id = cb.employee_id;
