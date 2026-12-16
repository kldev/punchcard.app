--liquibase formatted sql

--changeset developer:03-audit.call_log splitStatements:false
--comment: the call log

-- One row per procedure call through DbSession: who, what with which parameters (secrets masked), and how it ended.
-- Written by call_log_add outside the request's transaction, so refused and failed calls stay too.
-- acted_by: the owner who acted as user_id in their session (app.session_act_as); NULL when user_id acted itself.
CREATE TABLE audit.call_log
(
    id             bigint IDENTITY NOT NULL CONSTRAINT pk_call_log PRIMARY KEY,
    called_at      datetime2(3)    NOT NULL CONSTRAINT df_call_log_called_at DEFAULT SYSUTCDATETIME(),
    user_id        bigint          NULL,
    acted_by       bigint          NULL,
    procedure_name nvarchar(260)   NOT NULL,
    parameters     nvarchar(max)   NOT NULL,
    result         varchar(10)     NOT NULL CONSTRAINT ck_call_log_result CHECK (result IN ('success', 'refused', 'error')),
    error_number   int             NULL,
    problems       nvarchar(max)   NULL,
    duration_ms    int             NOT NULL,
    trace_id       varchar(55)     NULL
);

CREATE INDEX ix_call_log_called_at ON audit.call_log (called_at);
CREATE INDEX ix_call_log_user ON audit.call_log (user_id, called_at);
