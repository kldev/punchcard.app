--liquibase formatted sql

--changeset developer:20261214-03-create-account-with-employee splitStatements:false
--comment: create account with employee

-- An account for an employee who has none (docs/domain.md, Account). The employee is created first
-- (app.employee_create); an employee may stay without an account.
CREATE OR ALTER PROCEDURE app.accounts_create
    @user_id bigint,
    @employee_id bigint,
    @username nvarchar(100),
    @password_hash varchar(255),
    @new_user_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF LEN(ISNULL(@username, N'')) = 0
    BEGIN
        SET @problems = (SELECT 51044 AS number, '#/username' AS pointer,
                                N'A username has 1 to 100 characters.' AS detail FOR JSON PATH);
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM app.employees WHERE id = @employee_id)
        THROW 51405, N'The employee does not exist.', 1;

    IF EXISTS (SELECT 1 FROM app.accounts WITH (UPDLOCK, HOLDLOCK) WHERE employee_id = @employee_id)
        THROW 51910, N'The employee has an account already.', 1;

    IF EXISTS (SELECT 1 FROM app.accounts AS a WITH (UPDLOCK, HOLDLOCK) WHERE a.username = @username)
        THROW 51901, N'This username is already taken.', 1;

    INSERT app.accounts (employee_id, username, password_hash, changed_by)
    VALUES (@employee_id, @username, @password_hash, @user_id);
    SET @new_user_id = SCOPE_IDENTITY();

    -- Every account is an employee (docs/domain.md, Roles).
    INSERT app.account_roles (account_id, role, changed_by) VALUES (@new_user_id, 'employee', @user_id);
    SET @problems = NULL;
END;
