--liquibase formatted sql

--changeset developer:app.hours_entry_list runOnChange:true splitStatements:false
--comment: hours entries with the project and the account of the person

-- account_id: the account of the person, so a person reads their own hours.
CREATE OR ALTER VIEW app.hours_entry_list
AS
SELECT
    h.id,
    h.employee_id,
    acc.id AS account_id,
    p.code AS project_code,
    h.day,
    h.minutes,
    h.note,
    h.row_version,
    h.changed_at
FROM app.hours_entries AS h
JOIN app.projects AS p ON p.id = h.project_id
LEFT JOIN app.accounts AS acc ON acc.employee_id = h.employee_id;
