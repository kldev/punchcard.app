--liquibase formatted sql

--changeset developer:app.assignment_dates_change runOnChange:true splitStatements:false
--comment: assignment_dates_change (procedure)

-- The first and the last day of an assignment; no last day while open. The same dates again change nothing
-- (@changed = 0). Refused: an assignment that does not exist (51402), one of a closed project (51912); in @problems, all
-- at once, the problems of app.assignment_problems (51022, 51024, 51025), and shortening past a day with hours (51026,
-- docs/domain.md rule 8), listing those days. A cell cleared to zero has no entry and is not in the way.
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

    DECLARE @employee_id bigint, @project_id bigint, @old_starts_on date, @old_ends_on date;
    SELECT @employee_id = employee_id, @project_id = project_id, @old_starts_on = starts_on, @old_ends_on = ends_on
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

    -- The hours of this assignment: assignments of one person to one project do not overlap, so they are the person's
    -- hours on the project within its old dates. Locked, so no save adds one while this runs.
    DECLARE @before nvarchar(max), @after nvarchar(max);
    SELECT
        @before = STRING_AGG(CASE WHEN h.day < @starts_on THEN CONVERT(char(10), h.day, 23) END, ', ')
                  WITHIN GROUP (ORDER BY h.day),
        @after = STRING_AGG(CASE WHEN h.day > ISNULL(@ends_on, '9999-12-31') THEN CONVERT(char(10), h.day, 23) END, ', ')
                 WITHIN GROUP (ORDER BY h.day)
    FROM app.hours_entries AS h WITH (UPDLOCK, HOLDLOCK)
    WHERE h.employee_id = @employee_id AND h.project_id = @project_id
      AND h.day BETWEEN @old_starts_on AND ISNULL(@old_ends_on, '9999-12-31');

    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51026 AS number, '#/from' AS pointer, CONCAT(N'These days have hours: ', @before, N'.') AS detail
            WHERE @before IS NOT NULL
            UNION ALL
            SELECT 51026, '#/to', CONCAT(N'These days have hours: ', @after, N'.')
            WHERE @after IS NOT NULL
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    UPDATE app.assignments
    SET starts_on = @starts_on, ends_on = @ends_on, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @assignment_id
      AND EXISTS (SELECT starts_on, ends_on EXCEPT SELECT @starts_on, @ends_on);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    IF @changed = 1
        EXEC app.notify_assignment
            @user_id = @user_id,
            @event = 'dates',
            @employee_id = @employee_id,
            @project_id = @project_id,
            @starts_on = @starts_on,
            @ends_on = @ends_on;
    SET @problems = NULL;
END;
