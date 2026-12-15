--liquibase formatted sql

--changeset developer:20261215-29-hours-entries-table splitStatements:false
--comment: hours entries table

-- The total hours a person worked on a project on a day, as they typed it (docs/domain.md, Hours entry): the only source
-- of every sum. One entry per person, project and day; zero is no entry. Kept as whole minutes in steps of 15. Written
-- only by app.hours_week_save, by the person themself, so changed_by is always that person's account. Audited
-- (changeset 30).
CREATE TABLE app.hours_entries
(
    id          bigint IDENTITY NOT NULL CONSTRAINT pk_hours_entries PRIMARY KEY,
    employee_id bigint          NOT NULL CONSTRAINT fk_hours_entries_employee REFERENCES app.employees (id),
    project_id  bigint          NOT NULL CONSTRAINT fk_hours_entries_project REFERENCES app.projects (id),
    day         date            NOT NULL,
    minutes     int             NOT NULL,
    note        nvarchar(500)   NULL,
    row_version rowversion      NOT NULL,
    changed_by  bigint          NULL,
    changed_at  datetime2(3)    NOT NULL CONSTRAINT df_hours_entries_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT uq_hours_entries_cell UNIQUE (employee_id, day, project_id),
    CONSTRAINT ck_hours_entries_minutes CHECK (minutes > 0 AND minutes <= 1440 AND minutes % 15 = 0)
);

-- Reports and the project rules (an assignment shortened, a project closed) read a project's days.
CREATE INDEX ix_hours_entries_project_day ON app.hours_entries (project_id, day) INCLUDE (employee_id, minutes);
