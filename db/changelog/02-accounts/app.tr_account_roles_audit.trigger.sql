--liquibase formatted sql

--changeset developer:app.tr_account_roles_audit runOnChange:true splitStatements:false
--comment: the audit trigger of app.account_roles

-- The audit trigger of app.account_roles, made by audit.audit_trigger_create: whole rows to audit.change_log.
EXEC audit.audit_trigger_create @schema = N'app', @table = N'account_roles';
