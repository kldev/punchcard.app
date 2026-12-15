--liquibase formatted sql

--changeset developer:app.employee_rename runOnChange:true splitStatements:false
--comment: employee_rename (procedure)

-- A new name of an employee (docs/domain.md, Employee: 1 to 100 characters, 51054). The same name again changes nothing
-- (@changed = 0) and writes no audit row. An employee that does not exist is 51404.
CREATE OR ALTER PROCEDURE app.employee_rename
    @user_id bigint,
    @employee_id bigint,
    @name nvarchar(100),
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @name = TRIM(@name);
    IF LEN(ISNULL(@name, N'')) = 0
    BEGIN
        SET @problems = (SELECT 51054 AS number, '#/name' AS pointer,
                                N'A name has 1 to 100 characters.' AS detail FOR JSON PATH);
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM app.employees WITH (UPDLOCK, HOLDLOCK) WHERE id = @employee_id)
        THROW 51404, N'The employee does not exist.', 1;

    -- A binary comparison: a change of letter case only is a change too.
    UPDATE app.employees
    SET name = @name, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @employee_id AND name <> @name COLLATE Latin1_General_BIN;

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
