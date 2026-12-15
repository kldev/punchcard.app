--liquibase formatted sql

--changeset developer:app.project_list runOnChange:true splitStatements:false
--comment: projects for reading, planned hours in minutes

-- Hours of a project come with the hours table: they are always summed from it, never stored.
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
    p.changed_at
FROM app.projects AS p;
