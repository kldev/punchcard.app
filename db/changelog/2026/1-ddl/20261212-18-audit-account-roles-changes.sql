--liquibase formatted sql

--changeset developer:20261212-18-audit-account-roles-changes splitStatements:false
--comment: audit account roles changes


EXEC audit.audit_trigger_create @schema = N'app', @table = N'account_roles';
