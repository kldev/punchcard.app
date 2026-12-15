--liquibase formatted sql

--changeset developer:app.assignment_list runOnChange:true splitStatements:false
--comment: assignments with the employee, the account and the project

-- account_id: the account of the employee, so a person reads their own assignments (the rows of their hours sheet).
CREATE OR ALTER VIEW app.assignment_list
AS
SELECT
    a.id,
    a.employee_id,
    e.name AS employee_name,
    acc.id AS account_id,
    p.code AS project_code,
    p.name AS project_name,
    p.status AS project_status,
    a.starts_on,
    a.ends_on,
    a.changed_at
FROM app.assignments AS a
JOIN app.employees AS e ON e.id = a.employee_id
JOIN app.projects AS p ON p.id = a.project_id
LEFT JOIN app.accounts AS acc ON acc.employee_id = a.employee_id;
