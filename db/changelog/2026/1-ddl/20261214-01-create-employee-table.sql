--liquibase formatted sql

--changeset developer:20261214-01-create-employee-table splitStatements:false
--comment: create employees table

-- A person who works in the company (docs/domain.md, Employee). An account belongs to an employee; an employee may have
-- no account. Nothing is deleted: employment ends with employed_to. Audited (changeset 04).
CREATE TABLE app.employees
(
    id            bigint IDENTITY NOT NULL CONSTRAINT pk_employees PRIMARY KEY,
    name          nvarchar(100)   NOT NULL CONSTRAINT ck_employees_name CHECK (LEN(name) >= 1),
    supervisor_id bigint          NULL     CONSTRAINT fk_employees_supervisor REFERENCES app.employees (id),
    employed_from date            NOT NULL,
    employed_to   date            NULL,
    changed_by    bigint          NULL,
    changed_at    datetime2(3)    NOT NULL CONSTRAINT df_employees_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ck_employees_employment CHECK (employed_to IS NULL OR employed_to >= employed_from),
    CONSTRAINT ck_employees_not_own_supervisor CHECK (supervisor_id IS NULL OR supervisor_id <> id)
);

CREATE INDEX ix_employees_supervisor ON app.employees (supervisor_id) WHERE supervisor_id IS NOT NULL;
