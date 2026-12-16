--liquibase formatted sql

--changeset developer:app.project_list runOnChange:true splitStatements:false
--comment: projects for reading, planned hours in minutes

-- Hours of a project come with the hours table: they are always summed from it, never stored. minutes: all of them, of
-- everybody; people_now: the assignments that cover today (app.company_today), so a list shows who works on it now.
CREATE OR ALTER VIEW app.project_list
AS
SELECT
    p.id,
    p.code,
    p.name,
    p.status,
    p.starts_on,
    p.ends_on,
    p.planned_minutes,
    p.changed_at,
    (SELECT ISNULL(SUM(h.minutes), 0) FROM app.hours_entries AS h WHERE h.project_id = p.id) AS minutes,
    (
        SELECT COUNT(*)
        FROM app.assignments AS a
        CROSS JOIN app.company_today() AS t
        WHERE a.project_id = p.id AND a.starts_on <= t.today AND (a.ends_on IS NULL OR a.ends_on >= t.today)
    ) AS people_now
FROM app.projects AS p;
