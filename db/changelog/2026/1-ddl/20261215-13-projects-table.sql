--liquibase formatted sql

--changeset developer:20261215-13-projects-table splitStatements:false
--comment: projects table

-- Something hours are recorded on (docs/domain.md, Project). The code, such as PRJ-07, is what people type and see; it
-- never changes, and id is for the audit and the keys of other tables. Planned hours are kept as whole minutes in steps
-- of 15, as every number of hours. Nothing is deleted: a project ends as closed. Audited (changeset 14).
CREATE TABLE app.projects
(
    id              bigint IDENTITY NOT NULL CONSTRAINT pk_projects PRIMARY KEY,
    code            varchar(20)     NOT NULL CONSTRAINT ux_projects_code UNIQUE,
    name            nvarchar(100)   NOT NULL CONSTRAINT ck_projects_name CHECK (LEN(name) >= 1),
    status          varchar(20)     NOT NULL CONSTRAINT df_projects_status DEFAULT 'planned'
        CONSTRAINT ck_projects_status CHECK (status IN ('planned', 'active', 'on_hold', 'closed')),
    starts_on       date            NOT NULL,
    ends_on         date            NULL,
    planned_minutes int             NULL
        CONSTRAINT ck_projects_planned_minutes CHECK (planned_minutes > 0 AND planned_minutes % 15 = 0),
    changed_by      bigint          NULL,
    changed_at      datetime2(3)    NOT NULL CONSTRAINT df_projects_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ck_projects_dates CHECK (ends_on IS NULL OR ends_on >= starts_on),
    -- 2 to 20 upper-case letters, digits or dashes, starting with a letter (51020). The dashes go first: a dash inside
    -- [] would be read as a range.
    CONSTRAINT ck_projects_code CHECK (
        LEN(code) >= 2
        AND code COLLATE Latin1_General_BIN LIKE '[A-Z]%'
        AND REPLACE(code, '-', '') COLLATE Latin1_General_BIN NOT LIKE '%[^A-Z0-9]%'
    )
);
