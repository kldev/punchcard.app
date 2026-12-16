--liquibase formatted sql

--changeset developer:app.assignment_delete runOnChange:true splitStatements:false
--comment: assignment_delete (procedure)

-- Removes an assignment made by mistake (docs/domain.md, rule 9). Refused: an assignment that does not exist (51402), one
-- of a closed project (51912: its history stays), one with hours (51027: it is ended instead). The audit of a deleted
-- row takes changed_by from that row: first write who deletes it.
CREATE OR ALTER PROCEDURE app.assignment_delete
    @user_id bigint,
    @assignment_id bigint,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    DECLARE @employee_id bigint, @project_id bigint, @starts_on date, @ends_on date;
    SELECT @employee_id = employee_id, @project_id = project_id, @starts_on = starts_on, @ends_on = ends_on
    FROM app.assignments WITH (UPDLOCK, HOLDLOCK) WHERE id = @assignment_id;
    IF @project_id IS NULL
        THROW 51402, N'The assignment does not exist.', 1;
    IF (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE id = @project_id) = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    IF EXISTS (
        SELECT 1 FROM app.hours_entries WITH (UPDLOCK, HOLDLOCK)
        WHERE employee_id = @employee_id AND project_id = @project_id
          AND day BETWEEN @starts_on AND ISNULL(@ends_on, '9999-12-31')
    )
    BEGIN
        SET @problems = (SELECT 51027 AS number, CAST(NULL AS varchar(10)) AS pointer,
                                N'The assignment has hours: end it instead.' AS detail FOR JSON PATH);
        RETURN;
    END;

    -- The audit of a deleted row takes changed_by from that row: first write who deletes it.
    UPDATE app.assignments SET changed_by = @user_id, changed_at = SYSUTCDATETIME() WHERE id = @assignment_id;
    DELETE app.assignments WHERE id = @assignment_id;
    EXEC app.notify_assignment
        @user_id = @user_id,
        @event = 'delete',
        @employee_id = @employee_id,
        @project_id = @project_id,
        @starts_on = @starts_on,
        @ends_on = @ends_on;
    SET @problems = NULL;
END;
