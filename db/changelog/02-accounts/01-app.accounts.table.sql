--liquibase formatted sql

--changeset developer:01-app.accounts splitStatements:false
--comment: accounts

-- An account to sign in with (docs/domain.md, Account). Every account belongs to an employee, and one employee has one
-- account at most; the only exception is the technical account system (01-system-account.data.sql), which runs the
-- seed and is not a person. The password hash comes from .NET: the database never sees a password. Audited by its own
-- trigger (app.tr_accounts_audit), which ignores the sign-in columns.
CREATE TABLE app.accounts
(
    id                   bigint IDENTITY(1,1) NOT NULL,
    username             nvarchar(100)        NOT NULL,
    password_hash        nvarchar(255)        NULL,
    status               varchar(100)         NOT NULL CONSTRAINT df_accounts_status DEFAULT 'active',
    failed_attempts      smallint             NOT NULL CONSTRAINT df_accounts_failed_attempts DEFAULT 0,
    locked_until         datetime2            NULL,
    last_sign_in_at      datetime2            NULL,
    changed_by           bigint               NULL,
    changed_at           datetime2            NULL     CONSTRAINT df_accounts_changed_at DEFAULT SYSUTCDATETIME(),
    employee_id          bigint               NULL     CONSTRAINT fk_accounts_employee REFERENCES app.employees (id),
    -- Set when an owner gives a temporary password: the person may only change it, read who they are and sign out.
    must_change_password bit                  NOT NULL CONSTRAINT df_accounts_must_change_password DEFAULT 0,
    CONSTRAINT pk_accounts PRIMARY KEY (id),
    CONSTRAINT ux_accounts_username UNIQUE (username),
    CONSTRAINT ck_accounts_status CHECK (status IN ('active', 'blocked')),
    CONSTRAINT ck_accounts_employee CHECK (employee_id IS NOT NULL OR username = N'system')
);

CREATE UNIQUE INDEX ux_accounts_employee ON app.accounts (employee_id) WHERE employee_id IS NOT NULL;
