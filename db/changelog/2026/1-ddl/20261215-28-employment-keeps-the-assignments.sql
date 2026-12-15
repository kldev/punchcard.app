--liquibase formatted sql

--changeset developer:20261215-28-employment-keeps-the-assignments splitStatements:false
--comment: employment keeps the assignments

-- As changeset 20261215-02, and the employee's assignments stay within the employment (51024): dates that would leave one
-- outside are refused, naming how many; the assignments are ended or moved first.
CREATE OR ALTER PROCEDURE app.employee_employment_change
    @user_id bigint,
    @employee_id bigint,
    @employed_from date,
    @employed_to date = NULL,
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
            SELECT 51054 AS number, '#/employedFrom' AS pointer, N'Employment has a first day.' AS detail
            WHERE @employed_from IS NULL
            UNION ALL
            SELECT 51054, '#/employedTo', N'The end of employment is not before its start.'
            WHERE @employed_to < @employed_from
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    IF NOT EXISTS (SELECT 1 FROM app.employees WITH (UPDLOCK, HOLDLOCK) WHERE id = @employee_id)
        THROW 51404, N'The employee does not exist.', 1;

    -- Assignments made at the same time wait for this employee row (app.assignment_create locks it too).
    DECLARE @before int = (
        SELECT COUNT(*) FROM app.assignments WHERE employee_id = @employee_id AND starts_on < @employed_from
    );
    DECLARE @after int = (
        SELECT COUNT(*) FROM app.assignments
        WHERE employee_id = @employee_id AND ISNULL(ends_on, '9999-12-31') > ISNULL(@employed_to, '9999-12-31')
    );
    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51024 AS number, '#/employedFrom' AS pointer,
                   CONCAT(@before, N' assignment(s) start before this day; change them first.') AS detail
            WHERE @before > 0
            UNION ALL
            SELECT 51024, '#/employedTo',
                   CONCAT(@after, N' assignment(s) end after this day or are open; end them first.')
            WHERE @after > 0
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    UPDATE app.employees
    SET employed_from = @employed_from, employed_to = @employed_to, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @employee_id
      AND EXISTS (SELECT employed_from, employed_to EXCEPT SELECT @employed_from, @employed_to);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
