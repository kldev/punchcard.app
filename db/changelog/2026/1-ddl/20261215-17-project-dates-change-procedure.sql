--liquibase formatted sql

--changeset developer:20261215-17-project-dates-change-procedure splitStatements:false
--comment: project dates change procedure

-- The first and the last day of a project; no last day while the end is open. Invalid dates come back in @problems,
-- all at once (51022). The same dates again change nothing (@changed = 0). Refused: a project that does not exist
-- (51401), a closed project (51912). Assignments, when they come, must stay within the new dates (51024).
CREATE OR ALTER PROCEDURE app.project_dates_change
    @user_id bigint,
    @code varchar(20),
    @starts_on date,
    @ends_on date = NULL,
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51022 AS number, '#/startsOn' AS pointer, N'A project has a first day.' AS detail
            WHERE @starts_on IS NULL
            UNION ALL
            SELECT 51022, '#/endsOn', N'The end of a project is not before its start.'
            WHERE @ends_on < @starts_on
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    DECLARE @status varchar(20) = (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code);
    IF @status IS NULL
        THROW 51401, N'The project does not exist.', 1;
    IF @status = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    UPDATE app.projects
    SET starts_on = @starts_on, ends_on = @ends_on, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE code = @code
      AND EXISTS (SELECT starts_on, ends_on EXCEPT SELECT @starts_on, @ends_on);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
