--liquibase formatted sql

--changeset developer:20261212-20-account-role-remove-procedure splitStatements:false
--comment: account role remove procedure


-- Takes a role from an account. Not having it changes nothing (@removed = 0), so a repeated call is safe.
-- employee stays on every account, nobody changes their own roles, and at least one active owner always remains.
CREATE OR ALTER PROCEDURE app.account_role_remove
    @user_id bigint,
    @account_id bigint,
    @role varchar(20),
    @removed bit = NULL OUTPUT,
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

    IF @role = 'employee'
    BEGIN
        SET @problems = (SELECT 51056 AS number, '#/role' AS pointer,
                                N'Every account keeps the employee role.' AS detail FOR JSON PATH);
        RETURN;
    END;

    IF @account_id = @user_id
        THROW 51303, N'Nobody changes their own roles.', 1;

    IF NOT EXISTS (SELECT 1 FROM app.accounts WHERE id = @account_id AND username <> N'system')
        THROW 51405, N'The account does not exist.', 1;

    -- The owner rows stay locked to the end of the transaction: two owners taking the role from each other at once
    -- cannot both pass this check.
    IF @role = 'owner'
       AND EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @account_id AND role = 'owner')
       AND NOT EXISTS (
           SELECT 1
           FROM app.account_roles AS r WITH (UPDLOCK, HOLDLOCK)
           JOIN app.accounts AS a ON a.id = r.account_id
           WHERE r.role = 'owner' AND r.account_id <> @account_id AND a.status = 'active'
       )
        THROW 51905, N'At least one active owner always remains.', 1;

    -- The audit of a deleted row takes changed_by from that row: first write who removes the role.
    UPDATE app.account_roles
    SET changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE account_id = @account_id AND role = @role;

    DELETE app.account_roles WHERE account_id = @account_id AND role = @role;

    SET @removed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
