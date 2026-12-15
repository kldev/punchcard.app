--liquibase formatted sql

--changeset developer:20261215-31-months-table splitStatements:false
--comment: months table

-- The approval of one person's hours of one month, all projects at once (docs/domain.md, Month and comment). It starts
-- with the first entry of the month, in draft; app.hours_week_save adds it. Hours change only while it is draft or
-- returned (51901). The actions on it come with the months (send, approve, return). Audited (changeset 32).
CREATE TABLE app.months
(
    id                bigint IDENTITY NOT NULL CONSTRAINT pk_months PRIMARY KEY,
    employee_id       bigint          NOT NULL CONSTRAINT fk_months_employee REFERENCES app.employees (id),
    month             date            NOT NULL,
    status            varchar(20)     NOT NULL CONSTRAINT df_months_status DEFAULT 'draft',
    row_version       rowversion      NOT NULL,
    status_changed_at datetime2(3)    NOT NULL CONSTRAINT df_months_status_changed_at DEFAULT SYSUTCDATETIME(),
    changed_by        bigint          NULL,
    changed_at        datetime2(3)    NOT NULL CONSTRAINT df_months_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT uq_months_employee_month UNIQUE (employee_id, month),
    CONSTRAINT ck_months_month CHECK (DAY(month) = 1),
    CONSTRAINT ck_months_status CHECK (status IN ('draft', 'submitted', 'approved', 'returned'))
);
