--liquibase formatted sql

-- Called before there is a person (sign-in, the check of every request), so these are the only routines without
-- @user_id. They take a key hash or a username and return only that one account.

--changeset developer:20261212-14-sign-in-account splitStatements:false
--comment: the account of a username, for checking the password in .NET

CREATE OR ALTER FUNCTION app.sign_in_account(@username nvarchar(100))
RETURNS TABLE
AS
RETURN
    SELECT a.id, a.password_hash, a.status, a.locked_until
    FROM app.accounts AS a
    WHERE a.username = @username;

--changeset developer:20261212-14-session-start splitStatements:false
--comment: start a session after the password was checked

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
    SET last_sign_in_at = SYSUTCDATETIME(), failed_attemtps = 0, changed_by = @account_id, changed_at = SYSUTCDATETIME()
    WHERE id = @account_id;

    COMMIT;
END;

--changeset developer:20261212-14-session-check splitStatements:false
--comment: the account of a valid session; moves the time of last use at most once a minute

CREATE OR ALTER PROCEDURE app.session_check
    @key_hash binary(32),
    @max_age_minutes int = 480,
    @idle_minutes int = 30
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();
    DECLARE @session_id bigint, @account_id bigint, @last_used_at datetime2(3);

    SELECT @session_id = s.id, @account_id = s.account_id, @last_used_at = s.last_used_at
    FROM app.sessions AS s
    JOIN app.accounts AS a ON a.id = s.account_id
    WHERE s.key_hash = @key_hash
      AND s.ended_at IS NULL
      AND s.started_at > DATEADD(MINUTE, -@max_age_minutes, @now)
      AND s.last_used_at > DATEADD(MINUTE, -@idle_minutes, @now)
      AND a.status = 'active'
      AND (a.locked_until IS NULL OR a.locked_until <= @now);

    IF @session_id IS NULL
        RETURN; -- no rows: no valid session

    -- Not every click is a write.
    IF @last_used_at < DATEADD(MINUTE, -1, @now)
        UPDATE app.sessions SET last_used_at = @now WHERE id = @session_id;

    SELECT @account_id AS account_id;
END;

--changeset developer:20261212-14-session-end splitStatements:false
--comment: sign out: end the session of a key

CREATE OR ALTER PROCEDURE app.session_end
    @key_hash binary(32)
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    UPDATE app.sessions SET ended_at = SYSUTCDATETIME() WHERE key_hash = @key_hash AND ended_at IS NULL;
END;
