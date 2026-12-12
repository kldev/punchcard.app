--liquibase formatted sql

--changeset developer:20261212-01-create-project-schemas splitStatements:false
--comment: create project schemas

-- app: the application's tables, procedures, views and functions; audit: change log, call log and their routines.
-- EXEC: CREATE SCHEMA must be the only statement of its batch, and this changeset is one batch.
IF SCHEMA_ID(N'app') IS NULL
    EXEC (N'CREATE SCHEMA app');
IF SCHEMA_ID(N'audit') IS NULL
    EXEC (N'CREATE SCHEMA audit');
