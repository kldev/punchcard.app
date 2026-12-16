--liquibase formatted sql

--changeset developer:app.assignment_create runOnChange:true splitStatements:false
--comment: assignment_create (procedure)

-- Assigns an employee to a project (docs/domain.md, Assignment). Refused: an employee that does not exist (51404), a
-- project that does not exist (51401), a closed project (51912); the problems of app.assignment_problems come back in
-- @problems, all at once (51022, 51024, 51025).
CREATE OR ALTER PROCEDURE app.assignment_create
    @user_id bigint,
    @employee_id bigint,
    @project_code varchar(20),
    @starts_on date,
    @ends_on date = NULL,
    @new_assignment_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    -- The employee's and the project's dates stay as they are until the end of the transaction.
    IF NOT EXISTS (SELECT 1 FROM app.employees WITH (UPDLOCK, HOLDLOCK) WHERE id = @employee_id)
        THROW 51404, N'The employee does not exist.', 1;

    DECLARE @project_id bigint, @status varchar(20);
    SELECT @project_id = id, @status = status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @project_code;
    IF @project_id IS NULL
        THROW 51401, N'The project does not exist.', 1;
    IF @status = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    -- Two assignments of the person to the project made at once could each miss the other: lock the range.
    DECLARE @locked int = (
        SELECT COUNT(*) FROM app.assignments WITH (UPDLOCK, HOLDLOCK)
        WHERE employee_id = @employee_id AND project_id = @project_id
    );

    SET @problems = (
        SELECT number, pointer, detail
        FROM app.assignment_problems(NULL, @employee_id, @project_id, @starts_on, @ends_on)
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    INSERT app.assignments (employee_id, project_id, starts_on, ends_on, changed_by)
    VALUES (@employee_id, @project_id, @starts_on, @ends_on, @user_id);
    SET @new_assignment_id = SCOPE_IDENTITY();
    EXEC app.notify_assignment
        @user_id = @user_id,
        @event = 'create',
        @employee_id = @employee_id,
        @project_id = @project_id,
        @starts_on = @starts_on,
        @ends_on = @ends_on;
    SET @problems = NULL;
END;
