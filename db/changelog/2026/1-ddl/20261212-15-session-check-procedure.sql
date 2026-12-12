--liquibase formatted sql

--changeset developer:20261212-15-session-check-procedure splitStatements:false
--comment: the account of a valid session; moves the time of last use at most once a minute

-- Called before there is a person (sign-in, the check of every request), so these are the only routines without
-- @user_id. They take a key hash or a username and return only that one account.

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
