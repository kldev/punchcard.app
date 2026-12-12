--liquibase formatted sql

--changeset developer:20261212-14-session-start-procedure splitStatements:false
--comment: start a session after the password was checked

-- Called before there is a person (sign-in, the check of every request), so these are the only routines without
-- @user_id. They take a key hash or a username and return only that one account.

CREATE OR ALTER PROCEDURE app.session_start
    @account_id bigint,
    @key_hash binary(32),
    @session_id bigint = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @account_id IS NULL OR @key_hash IS NULL
        THROW 50005, N'A session needs an account and a key hash.', 1;

    BEGIN TRANSACTION;

    INSERT app.sessions (account_id, key_hash) VALUES (@account_id, @key_hash);
    SET @session_id = SCOPE_IDENTITY();

    UPDATE app.accounts
    SET last_sign_in_at = SYSUTCDATETIME(), failed_attempts = 0, changed_by = @account_id, changed_at = SYSUTCDATETIME()
    WHERE id = @account_id;

    COMMIT;
END;
