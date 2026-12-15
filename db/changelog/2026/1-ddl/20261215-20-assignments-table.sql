--liquibase formatted sql

--changeset developer:20261215-20-assignments-table splitStatements:false
--comment: assignments table

-- Who may record hours on what, and when (docs/domain.md, Assignment): an employee on a project from the first day to the
-- last one, both counting; no last day while open. One person can have several on one project, one after another, never
-- overlapping (51025, app.assignment_problems). Audited (changeset 21).
CREATE TABLE app.assignments
(
    id          bigint IDENTITY NOT NULL CONSTRAINT pk_assignments PRIMARY KEY,
    employee_id bigint          NOT NULL CONSTRAINT fk_assignments_employee REFERENCES app.employees (id),
    project_id  bigint          NOT NULL CONSTRAINT fk_assignments_project REFERENCES app.projects (id),
    starts_on   date            NOT NULL,
    ends_on     date            NULL,
    changed_by  bigint          NULL,
    changed_at  datetime2(3)    NOT NULL CONSTRAINT df_assignments_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ck_assignments_dates CHECK (ends_on IS NULL OR ends_on >= starts_on)
);

-- The overlap check locks the range of one person on one project; the hours sheet reads a person's assignments.
CREATE INDEX ix_assignments_employee_project ON app.assignments (employee_id, project_id, starts_on);
CREATE INDEX ix_assignments_project ON app.assignments (project_id, starts_on);
