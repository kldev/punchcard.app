--liquibase formatted sql

--changeset developer:20261215-24-assignment-dates-change-procedure splitStatements:false
--comment: assignment dates change procedure

-- The first and the last day of an assignment; no last day while open. The same dates again change nothing
-- (@changed = 0). Refused: an assignment that does not exist (51402), one of a closed project (51912); the problems of
-- app.assignment_problems in @problems, all at once (51022, 51024, 51025). Shortening past a day with hours (51026)
-- will be refused once hours exist.
CREATE OR ALTER PROCEDURE app.assignment_dates_change
    @user_id bigint,
    @assignment_id bigint,
    @starts_on date,
    @ends_on date = NULL,
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    DECLARE @employee_id bigint, @project_id bigint;
    SELECT @employee_id = employee_id, @project_id = project_id
    FROM app.assignments WITH (UPDLOCK, HOLDLOCK) WHERE id = @assignment_id;
    IF @employee_id IS NULL
        THROW 51402, N'The assignment does not exist.', 1;

    DECLARE @locked int = (SELECT COUNT(*) FROM app.employees WITH (UPDLOCK, HOLDLOCK) WHERE id = @employee_id);
    IF (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE id = @project_id) = 'closed'
        THROW 51912, N'A closed project does not change.', 1;
    SET @locked = (
        SELECT COUNT(*) FROM app.assignments WITH (UPDLOCK, HOLDLOCK)
        WHERE employee_id = @employee_id AND project_id = @project_id
    );

    SET @problems = (
        SELECT number, pointer, detail
        FROM app.assignment_problems(@assignment_id, @employee_id, @project_id, @starts_on, @ends_on)
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    UPDATE app.assignments
    SET starts_on = @starts_on, ends_on = @ends_on, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @assignment_id
      AND EXISTS (SELECT starts_on, ends_on EXCEPT SELECT @starts_on, @ends_on);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
