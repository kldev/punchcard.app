--liquibase formatted sql

--changeset developer:app.employee_supervisor_change runOnChange:true splitStatements:false
--comment: employee_supervisor_change (procedure)

-- Who approves the employee's months (docs/domain.md, Employee); NULL for a person at the top. The same supervisor again
-- changes nothing (@changed = 0). Refused: an employee that does not exist (51404), a supervisor that does not exist
-- (51406), a supervisor who is the employee or reports to them, directly or not (51911).
CREATE OR ALTER PROCEDURE app.employee_supervisor_change
    @user_id bigint,
    @employee_id bigint,
    @supervisor_id bigint = NULL,
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF NOT EXISTS (SELECT 1 FROM app.employees WITH (UPDLOCK, HOLDLOCK) WHERE id = @employee_id)
        THROW 51404, N'The employee does not exist.', 1;

    IF @supervisor_id IS NOT NULL
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM app.employees WHERE id = @supervisor_id)
            THROW 51406, N'The supervisor does not exist.', 1;

        -- Two changes at once could each pass the check and close a circle together (A under B, B under A): changes of
        -- supervisors wait for each other until the end of the transaction.
        EXEC sp_getapplock @Resource = N'app.employees.supervisor_id', @LockMode = 'Exclusive', @LockOwner = 'Transaction';

        -- Walk up from the new supervisor; reaching the employee would close a circle. MAXRECURSION stops the walk even
        -- if a circle existed already.
        DECLARE @circle bit = 0;
        WITH chain AS (
            SELECT id, supervisor_id FROM app.employees WHERE id = @supervisor_id
            UNION ALL
            SELECT e.id, e.supervisor_id FROM app.employees AS e JOIN chain AS c ON e.id = c.supervisor_id
        )
        SELECT @circle = 1 FROM chain WHERE id = @employee_id OPTION (MAXRECURSION 1000);
        IF @circle = 1
            THROW 51911, N'The supervisor is the employee or reports to them.', 1;
    END;

    UPDATE app.employees
    SET supervisor_id = @supervisor_id, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @employee_id
      AND EXISTS (SELECT supervisor_id EXCEPT SELECT @supervisor_id);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
