--liquibase formatted sql

--changeset developer:app.tr_employees_audit runOnChange:true splitStatements:false
--comment: the audit trigger of app.employees

-- The audit trigger of app.employees, made by audit.audit_trigger_create: whole rows to audit.change_log.
EXEC audit.audit_trigger_create @schema = N'app', @table = N'employees';
