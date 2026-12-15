--liquibase formatted sql

--changeset developer:20261215-32-audit-months-changes splitStatements:false
--comment: audit months changes

EXEC audit.audit_trigger_create @schema = N'app', @table = N'months';
