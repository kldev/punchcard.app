--liquibase formatted sql

--changeset developer:01-app.sessions splitStatements:false
--comment: sessions

-- One signed-in browser. The cookie holds a random key; only its SHA-256 is kept here, so a copy of the database signs
-- nobody in. A session ends on sign-out (ended_at), after its maximum age, after idle time, or when the account stops
-- being active. Not audited: last_used_at moves every minute of use.
-- acting_as_account_id: an owner acts as this account (app.session_act_as) until app.session_act_end; the session stays
-- the owner's, so it ends with the owner's account, not with the other one.
CREATE TABLE app.sessions
(
    id                   bigint IDENTITY NOT NULL CONSTRAINT pk_sessions PRIMARY KEY,
    account_id           bigint          NOT NULL CONSTRAINT fk_sessions_account REFERENCES app.accounts (id),
    key_hash             binary(32)      NOT NULL,
    started_at           datetime2(3)    NOT NULL CONSTRAINT df_sessions_started_at DEFAULT SYSUTCDATETIME(),
    last_used_at         datetime2(3)    NOT NULL CONSTRAINT df_sessions_last_used_at DEFAULT SYSUTCDATETIME(),
    ended_at             datetime2(3)    NULL,
    acting_as_account_id bigint          NULL CONSTRAINT fk_sessions_acting_as REFERENCES app.accounts (id),
    CONSTRAINT ux_sessions_key_hash UNIQUE (key_hash)
);

CREATE INDEX ix_sessions_account ON app.sessions (account_id) WHERE ended_at IS NULL;
