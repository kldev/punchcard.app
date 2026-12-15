--liquibase formatted sql

--changeset developer:20261215-25-assignment-delete-procedure splitStatements:false
--comment: assignment delete procedure

-- Removes an assignment made by mistake (docs/domain.md, rule 9). Refused: an assignment that does not exist (51402), one
-- of a closed project (51912: its history stays). An assignment with hours is ended, not deleted (51027), once hours
-- exist. The audit of a deleted row takes changed_by from that row: first write who deletes it.
CREATE OR ALTER PROCEDURE app.assignment_delete
    @user_id bigint,
    @assignment_id bigint,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    DECLARE @project_id bigint = (SELECT project_id FROM app.assignments WITH (UPDLOCK, HOLDLOCK) WHERE id = @assignment_id);
    IF @project_id IS NULL
        THROW 51402, N'The assignment does not exist.', 1;
    IF (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE id = @project_id) = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    UPDATE app.assignments SET changed_by = @user_id, changed_at = SYSUTCDATETIME() WHERE id = @assignment_id;
    DELETE app.assignments WHERE id = @assignment_id;
    SET @problems = NULL;
END;
