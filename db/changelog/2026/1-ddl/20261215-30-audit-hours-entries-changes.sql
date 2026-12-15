--liquibase formatted sql

--changeset developer:20261215-30-audit-hours-entries-changes splitStatements:false
--comment: audit hours entries changes

EXEC audit.audit_trigger_create @schema = N'app', @table = N'hours_entries';
