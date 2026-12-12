--liquibase formatted sql

--changeset developer:20261212-04-audit-accounts-changes splitStatements:false
--comment: audit accounts changes

EXEC audit_trigger_create @table = N'accounts';

