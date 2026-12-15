--liquibase formatted sql

--changeset developer:app.tr_hours_entries_audit runOnChange:true splitStatements:false
--comment: the audit trigger of app.hours_entries

-- The audit trigger of app.hours_entries, made by audit.audit_trigger_create: whole rows to audit.change_log.
EXEC audit.audit_trigger_create @schema = N'app', @table = N'hours_entries';
