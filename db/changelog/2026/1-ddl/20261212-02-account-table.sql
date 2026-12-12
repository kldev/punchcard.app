--liquibase formatted sql

--changeset developer:20261212-02-account-table splitStatements:false
--comment: account table

create table app.accounts (
    id              bigint IDENTITY(1,1)   not null,
    username        NVARCHAR(100)       not null,   
    password_hash    NVARCHAR(255)       null,
    status          VARCHAR(100)        not null    CONSTRAINT df_accounts_status DEFAULT 'active',
    failed_attemtps  smallint            not null    CONSTRAINT df_accounts_failedAttemtps DEFAULT 0,
    locked_until     DATETIME2           null,
    last_sign_in_at    DATETIME2           null,
    CONSTRAINT pk_accounts PRIMARY KEY (id),
    CONSTRAINT ux_accounts_username UNIQUE (username),
    CONSTRAINT ck_app_data_hours_minutes CHECK (status in ('active', 'disabled'))
)
