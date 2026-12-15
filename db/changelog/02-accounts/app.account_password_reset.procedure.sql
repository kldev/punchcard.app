--liquibase formatted sql

--changeset developer:app.account_password_reset runOnChange:true splitStatements:false
--comment: account_password_reset (procedure)

-- An owner gives an account a temporary password (docs/domain.md, Account: a forgotten password is reset by an owner).
-- The hash comes from .NET: the database never sees a password. The person must change it at the next sign-in
-- (must_change_password); a lock after wrong passwords is lifted, and open sessions end. Refused: one's own account
-- (51305: change it instead, with the current one), an account that does not exist (51405).
CREATE OR ALTER PROCEDURE app.account_password_reset
    @user_id bigint,
    @account_id bigint,
    @password_hash varchar(255),
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF @password_hash IS NULL
        THROW 50008, N'A new password needs its hash.', 1;

    IF @account_id = @user_id
        THROW 51305, N'Nobody resets their own password; change it with the current one.', 1;

    UPDATE app.accounts
    SET password_hash = @password_hash,
        must_change_password = 1,
        failed_attempts = 0,
        locked_until = NULL,
        changed_by = @user_id,
        changed_at = SYSUTCDATETIME()
    WHERE id = @account_id AND username <> N'system';

    IF @@ROWCOUNT = 0
        THROW 51405, N'The account does not exist.', 1;

    UPDATE app.sessions SET ended_at = SYSUTCDATETIME() WHERE account_id = @account_id AND ended_at IS NULL;
    SET @problems = NULL;
END;
