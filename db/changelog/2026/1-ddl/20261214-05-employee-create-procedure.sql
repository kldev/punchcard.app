--liquibase formatted sql

--changeset developer:20261214-05-employee-create-procedure splitStatements:false
--comment: employee create procedure



-- A new employee (docs/domain.md, Employee), without an account: app.accounts_create gives one later, or never.
-- Invalid data comes back in @problems, all at once (51054); a supervisor that does not exist is 51406.
CREATE OR ALTER PROCEDURE app.employee_create
    @user_id bigint,
    @name nvarchar(100),
    @employed_from date,
    @employed_to date = NULL,
    @supervisor_id bigint = NULL,
    @new_employee_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @name = TRIM(@name);

    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51054 AS number, '#/name' AS pointer, N'A name has 1 to 100 characters.' AS detail
            WHERE LEN(ISNULL(@name, N'')) = 0
            UNION ALL
            SELECT 51054, '#/employedFrom', N'Employment has a first day.'
            WHERE @employed_from IS NULL
            UNION ALL
            SELECT 51054, '#/employedTo', N'The end of employment is not before its start.'
            WHERE @employed_to < @employed_from
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    IF @supervisor_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM app.employees WHERE id = @supervisor_id)
        THROW 51406, N'The supervisor does not exist.', 1;

    INSERT app.employees (name, supervisor_id, employed_from, employed_to, changed_by)
    VALUES (@name, @supervisor_id, @employed_from, @employed_to, @user_id);
    SET @new_employee_id = SCOPE_IDENTITY();
    SET @problems = NULL;
END;
