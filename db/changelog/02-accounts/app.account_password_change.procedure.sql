--liquibase formatted sql

--changeset developer:app.account_password_change runOnChange:true splitStatements:false
--comment: account_password_change (procedure)

-- A person changes their own password (docs/domain.md, Account). .NET checked the current one (51053) and the rules of
-- the new one, and passes only its hash. The other sessions of the account end; @session_id, the one making the change,
-- stays. must_change_password is cleared.
CREATE OR ALTER PROCEDURE app.account_password_change
    @user_id bigint,
    @session_id bigint = NULL,
    @password_hash varchar(255),
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF @password_hash IS NULL
        THROW 50008, N'A new password needs its hash.', 1;

    UPDATE app.accounts
    SET password_hash = @password_hash,
        must_change_password = 0,
        changed_by = @user_id,
        changed_at = SYSUTCDATETIME()
    WHERE id = @user_id;

    IF @@ROWCOUNT = 0
        THROW 51405, N'The account does not exist.', 1;

    UPDATE app.sessions
    SET ended_at = SYSUTCDATETIME()
    WHERE account_id = @user_id AND ended_at IS NULL AND id <> ISNULL(@session_id, 0);
    SET @problems = NULL;
END;
