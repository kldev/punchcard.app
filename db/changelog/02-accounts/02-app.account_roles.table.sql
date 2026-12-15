--liquibase formatted sql

--changeset developer:02-app.account_roles splitStatements:false
--comment: the roles of accounts

-- The roles of an account (docs/domain.md, Roles): employee every account has, manager and owner are added. Stored as
-- codes. id and changed_by are for the audit trigger (audit.change_record joins rows by id).
CREATE TABLE app.account_roles
(
    id         bigint IDENTITY NOT NULL CONSTRAINT pk_account_roles PRIMARY KEY,
    account_id bigint          NOT NULL CONSTRAINT fk_account_roles_account REFERENCES app.accounts (id),
    role       varchar(20)     NOT NULL CONSTRAINT ck_account_roles_role CHECK (role IN ('employee', 'manager', 'owner')),
    changed_by bigint          NULL,
    changed_at datetime2(3)    NOT NULL CONSTRAINT df_account_roles_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ux_account_roles_account_role UNIQUE (account_id, role)
);
