--liquibase formatted sql

--changeset developer:20261215-21-audit-assignments-changes splitStatements:false
--comment: audit assignments changes

EXEC audit.audit_trigger_create @schema = N'app', @table = N'assignments';
