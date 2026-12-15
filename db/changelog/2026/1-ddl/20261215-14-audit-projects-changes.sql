--liquibase formatted sql

--changeset developer:20261215-14-audit-projects-changes splitStatements:false
--comment: audit projects changes

EXEC audit.audit_trigger_create @schema = N'app', @table = N'projects';
