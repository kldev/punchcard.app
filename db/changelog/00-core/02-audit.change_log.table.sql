--liquibase formatted sql

--changeset developer:02-audit.change_log splitStatements:false
--comment: the change log

-- Whole rows before and after every change of an audited table, written by the triggers audit.audit_trigger_create
-- makes (and the accounts' own trigger) through audit.change_record.
-- changed_by is the account in the row; acted_by the owner who acted as it (SESSION_CONTEXT acted_by, set by the API),
-- NULL when it acted itself.
CREATE TABLE audit.change_log
(
    id         bigint IDENTITY  NOT NULL CONSTRAINT pk_audit_change_log PRIMARY KEY,
    table_name nvarchar(260)    NOT NULL,
    row_id     bigint NOT NULL,
    action     varchar(10)      NOT NULL CONSTRAINT ck_audit_change_log_action CHECK (action IN ('insert', 'update', 'delete')),
    old_row    nvarchar(max)    NULL,
    new_row    nvarchar(max)    NULL,
    changed_by bigint NULL,
    acted_by   bigint NULL,
    changed_at datetime2(3)     NOT NULL
);

CREATE INDEX ix_audit_change_log_row ON audit.change_log (table_name, row_id, changed_at);
-- The Audit screen: every change, the newest first (app.audit_change_list).
CREATE INDEX ix_audit_change_log_changed_at ON audit.change_log (changed_at);
