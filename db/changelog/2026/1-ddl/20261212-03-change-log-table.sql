--liquibase formatted sql

--changeset developer:20261212-03-change-log-table splitStatements:false
--comment: change log table

CREATE TABLE audit.change_log
(
    id         bigint IDENTITY  NOT NULL CONSTRAINT pk_audit_change_log PRIMARY KEY,
    table_name nvarchar(260)    NOT NULL,
    row_id     bigint NOT NULL,
    action     varchar(10)      NOT NULL CONSTRAINT ck_audit_change_log_action CHECK (action IN ('insert', 'update', 'delete')),
    old_row    nvarchar(max)    NULL,
    new_row    nvarchar(max)    NULL,
    changed_by bigint NULL,
    changed_at datetime2(3)     NOT NULL
);

CREATE INDEX ix_audit_change_log_row ON audit.change_log (table_name, row_id, changed_at);
