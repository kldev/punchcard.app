--liquibase formatted sql

--changeset developer:20261212-24-sign-in-log-table splitStatements:false
--comment: sign in log table


-- Every sign-in attempt (docs/domain.md, Session: signing in and failed attempts are recorded with time and account).
-- The password is never here, not even a wrong one; for an unknown username not even the typed text (people type their
-- password into the username field), so account_id is NULL. Signing out is ended_at in app.sessions.
-- result: signed_in, wrong_password, locked (an attempt while locked), not_active (blocked or without a password),
-- unknown_user. locked_until is set on the wrong password that locked signing in.
CREATE TABLE audit.sign_in_log
(
    id           bigint IDENTITY NOT NULL CONSTRAINT pk_sign_in_log PRIMARY KEY,
    attempted_at datetime2(3)    NOT NULL CONSTRAINT df_sign_in_log_attempted_at DEFAULT SYSUTCDATETIME(),
    account_id   bigint          NULL CONSTRAINT fk_sign_in_log_account REFERENCES app.accounts (id),
    result       varchar(20)     NOT NULL CONSTRAINT ck_sign_in_log_result
                                     CHECK (result IN ('signed_in', 'wrong_password', 'locked', 'not_active', 'unknown_user')),
    session_id   bigint          NULL CONSTRAINT fk_sign_in_log_session REFERENCES app.sessions (id),
    locked_until datetime2(3)    NULL,
    ip_address   varchar(45)     NULL,
    user_agent   nvarchar(200)   NULL,
    trace_id     varchar(55)     NULL
);

CREATE INDEX ix_sign_in_log_account ON audit.sign_in_log (account_id, attempted_at);
CREATE INDEX ix_sign_in_log_attempted_at ON audit.sign_in_log (attempted_at);
