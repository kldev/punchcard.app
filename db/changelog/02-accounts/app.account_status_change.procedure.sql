--liquibase formatted sql

--changeset developer:app.account_status_change runOnChange:true splitStatements:false
--comment: account_status_change (procedure)

-- Blocks or unblocks an account (docs/domain.md, Account). Blocking ends its open sessions. The same status again changes
-- nothing (@changed = 0). Refused: a status that is not active or blocked (51058), one's own account (51303), an account
-- that does not exist (51405), blocking the last active owner (51905).
CREATE OR ALTER PROCEDURE app.account_status_change
    @user_id bigint,
    @account_id bigint,
    @status varchar(20),
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF ISNULL(@status, '') NOT IN ('active', 'blocked')
    BEGIN
        SET @problems = (SELECT 51058 AS number, '#/status' AS pointer,
                                N'A status is active or blocked.' AS detail FOR JSON PATH);
        RETURN;
    END;

    IF @account_id = @user_id
        THROW 51303, N'Nobody blocks or unblocks their own account.', 1;

    IF NOT EXISTS (SELECT 1 FROM app.accounts WITH (UPDLOCK, HOLDLOCK) WHERE id = @account_id AND username <> N'system')
        THROW 51405, N'The account does not exist.', 1;

    -- As in app.account_role_remove: the owner rows stay locked to the end of the transaction, so two owners blocking
    -- each other at once cannot both pass.
    IF @status = 'blocked'
       AND EXISTS (
           SELECT 1 FROM app.account_roles AS r JOIN app.accounts AS a ON a.id = r.account_id
           WHERE r.account_id = @account_id AND r.role = 'owner' AND a.status = 'active'
       )
       AND NOT EXISTS (
           SELECT 1
           FROM app.account_roles AS r WITH (UPDLOCK, HOLDLOCK)
           JOIN app.accounts AS a ON a.id = r.account_id
           WHERE r.role = 'owner' AND r.account_id <> @account_id AND a.status = 'active'
       )
        THROW 51905, N'At least one active owner always remains.', 1;

    UPDATE app.accounts
    SET status = @status, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @account_id AND status <> @status;
    SET @changed = CAST(@@ROWCOUNT AS bit);

    -- The session check refuses a blocked account anyway; ending the sessions makes it final and visible.
    IF @changed = 1 AND @status = 'blocked'
        UPDATE app.sessions SET ended_at = SYSUTCDATETIME() WHERE account_id = @account_id AND ended_at IS NULL;

    SET @problems = NULL;
END;
