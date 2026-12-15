--liquibase formatted sql

--changeset developer:20261212-19-account-role-add-procedure splitStatements:false
--comment: account role add procedure


-- Gives an account a role. Having it already changes nothing (@added = 0), so a repeated call is safe.
CREATE OR ALTER PROCEDURE app.account_role_add
    @user_id bigint,
    @account_id bigint,
    @role varchar(20),
    @added bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF ISNULL(@role, '') NOT IN ('employee', 'manager', 'owner')
    BEGIN
        SET @problems = (SELECT 51055 AS number, '#/role' AS pointer,
                                N'A role is employee, manager or owner.' AS detail FOR JSON PATH);
        RETURN;
    END;

    IF @account_id = @user_id
        THROW 51303, N'Nobody changes their own roles.', 1;

    IF NOT EXISTS (SELECT 1 FROM app.accounts WHERE id = @account_id AND username <> N'system')
        THROW 51405, N'The account does not exist.', 1;

    INSERT app.account_roles (account_id, role, changed_by)
    SELECT @account_id, @role, @user_id
    WHERE NOT EXISTS (
        SELECT 1 FROM app.account_roles WITH (UPDLOCK, HOLDLOCK) WHERE account_id = @account_id AND role = @role
    );

    SET @added = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
