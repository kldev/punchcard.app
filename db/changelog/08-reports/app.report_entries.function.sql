--liquibase formatted sql

--changeset developer:app.report_entries runOnChange:true splitStatements:false
--comment: hours entries of a period for the reports

-- Every hours entry from @from to @to (both days count), with what the reports group and filter by (docs/domain.md,
-- Reports): the person, their current supervisor and account, the project, the Monday of the week, and whether its
-- month is approved. Hours of every status count; approved says which are approved and which not yet (rule 12). Sums
-- are never stored: the reports add these rows up.
CREATE OR ALTER FUNCTION app.report_entries(@from date, @to date)
RETURNS TABLE
AS
RETURN
    SELECT
        h.id,
        h.employee_id,
        e.name AS employee_name,
        e.supervisor_id,
        acc.id AS account_id,
        p.code AS project_code,
        p.name AS project_name,
        h.day,
        -- Monday of the week, whatever DATEFIRST is: 1900-01-01 was a Monday.
        DATEADD(day, -(DATEDIFF(day, '19000101', h.day) % 7), h.day) AS week,
        h.minutes,
        CAST(IIF(m.status = 'approved', 1, 0) AS bit) AS approved
    FROM app.hours_entries AS h
    JOIN app.employees AS e ON e.id = h.employee_id
    JOIN app.projects AS p ON p.id = h.project_id
    LEFT JOIN app.accounts AS acc ON acc.employee_id = h.employee_id
    LEFT JOIN app.months AS m ON m.employee_id = h.employee_id AND m.month = DATEFROMPARTS(YEAR(h.day), MONTH(h.day), 1)
    WHERE h.day BETWEEN @from AND @to;
