--liquibase formatted sql

--changeset developer:app.accounts_create runOnChange:true splitStatements:false
--comment: accounts_create (procedure)

-- An account for an employee who has none (docs/domain.md, Account). The employee is created first
-- (app.employee_create); an employee may stay without an account. @must_change_password 1: the password is temporary
-- and the first sign-in asks for a new one, as after app.account_password_reset (an owner creating an account through
-- the API); 0 for the seed.
CREATE OR ALTER PROCEDURE app.accounts_create
    @user_id bigint,
    @employee_id bigint,
    @username nvarchar(100),
    @password_hash varchar(255),
    @must_change_password bit = 0,
    @new_user_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    -- A username is kept in lower case: 3 to 32 letters a-z, digits, dot, dash and underscore (51050). The API checks
    -- the same first; this is the guarantee. DATALENGTH, because LEN ignores trailing spaces.
    SET @username = LOWER(@username);
    IF @username IS NULL
        OR DATALENGTH(@username) / 2 NOT BETWEEN 3 AND 32
        OR REPLACE(@username, N'-', N'') COLLATE Latin1_General_BIN LIKE N'%[^a-z0-9._]%' -- a dash in [] would be a range
    BEGIN
        SET @problems = (SELECT 51050 AS number, '#/username' AS pointer,
                                N'A username has 3 to 32 characters: lower-case letters, digits, dot, dash and underscore.' AS detail
                         FOR JSON PATH);
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM app.employees WHERE id = @employee_id)
        THROW 51404, N'The employee does not exist.', 1;

    IF EXISTS (SELECT 1 FROM app.accounts WITH (UPDLOCK, HOLDLOCK) WHERE employee_id = @employee_id)
        THROW 51910, N'The employee has an account already.', 1;

    -- Every username is stored in lower case, so Ada and ada are the same username.
    IF EXISTS (SELECT 1 FROM app.accounts AS a WITH (UPDLOCK, HOLDLOCK) WHERE a.username = @username)
        THROW 51904, N'This username is already taken.', 1;

    INSERT app.accounts (employee_id, username, password_hash, must_change_password, changed_by)
    VALUES (@employee_id, @username, @password_hash, ISNULL(@must_change_password, 0), @user_id);
    SET @new_user_id = SCOPE_IDENTITY();

    -- Every account is an employee (docs/domain.md, Roles).
    INSERT app.account_roles (account_id, role, changed_by) VALUES (@new_user_id, 'employee', @user_id);
    SET @problems = NULL;
END;
