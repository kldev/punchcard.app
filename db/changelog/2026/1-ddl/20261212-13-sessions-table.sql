--liquibase formatted sql

--changeset developer:20261212-13-sessions-table splitStatements:false
--comment: sessions table

-- One signed-in browser. The cookie holds a random key; only its SHA-256 is kept here, so a copy of the database signs
-- nobody in. A session ends on sign-out (ended_at), after its maximum age, after idle time, or when the account stops
-- being active. Not audited: last_used_at moves every minute of use.
CREATE TABLE app.sessions
(
    id           bigint IDENTITY NOT NULL CONSTRAINT pk_sessions PRIMARY KEY,
    account_id   bigint          NOT NULL CONSTRAINT fk_sessions_account REFERENCES app.accounts (id),
    key_hash     binary(32)      NOT NULL,
    started_at   datetime2(3)    NOT NULL CONSTRAINT df_sessions_started_at DEFAULT SYSUTCDATETIME(),
    last_used_at datetime2(3)    NOT NULL CONSTRAINT df_sessions_last_used_at DEFAULT SYSUTCDATETIME(),
    ended_at     datetime2(3)    NULL,
    CONSTRAINT ux_sessions_key_hash UNIQUE (key_hash)
);

CREATE INDEX ix_sessions_account ON app.sessions (account_id) WHERE ended_at IS NULL;
