--liquibase formatted sql

--changeset developer:20261212-23-session-check-ignores-the-sign-in-lock splitStatements:false
--comment: session check ignores the sign-in lock


-- As changeset 15, without the sign-in lock: locked_until stops new sign-ins only. Five wrong passwords typed by anybody
-- who knows the username must not end the sessions of the person (docs/domain.md, Session: a session ends when the
-- account is blocked, which is the status).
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
      AND a.status = 'active';

    IF @session_id IS NULL
        RETURN; -- no rows: no valid session

    -- Not every click is a write.
    IF @last_used_at < DATEADD(MINUTE, -1, @now)
        UPDATE app.sessions SET last_used_at = @now WHERE id = @session_id;

    -- The roles are read on every request, so a change of roles works on the next one (docs/domain.md, Roles).
    SELECT
        @account_id AS account_id,
        (SELECT STRING_AGG(r.role, ',') WITHIN GROUP (ORDER BY r.role)
         FROM app.account_roles AS r
         WHERE r.account_id = @account_id) AS roles;
END;
