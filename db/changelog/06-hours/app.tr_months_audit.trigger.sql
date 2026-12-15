--liquibase formatted sql

--changeset developer:app.tr_months_audit runOnChange:true splitStatements:false
--comment: the audit trigger of app.months

-- The audit trigger of app.months, made by audit.audit_trigger_create: whole rows to audit.change_log.
EXEC audit.audit_trigger_create @schema = N'app', @table = N'months';
