--liquibase formatted sql

--changeset developer:20261212-06-audit-accounts-changes splitStatements:false
--comment: audit accounts changes

EXEC audit.audit_trigger_create @schema = N'app', @table = N'accounts';

