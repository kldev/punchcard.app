--liquibase formatted sql

--changeset developer:20261214-04-audit-employees-changes splitStatements:false
--comment: audit employees changes


EXEC audit.audit_trigger_create @schema = N'app', @table = N'employees';
