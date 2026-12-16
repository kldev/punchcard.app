--liquibase formatted sql

--changeset developer:app.session_check runOnChange:true splitStatements:false
--comment: session_check (procedure)

-- Called before there is a person (the check of every request), so without @user_id: it takes a key hash and returns
-- only that session's account. A session ends on sign-out, after its maximum age or idle time, when the account is
-- blocked, and on the day after the employee's last day (docs/domain.md, Session and Account). The sign-in lock
-- (locked_until) stops new sign-ins only: five wrong passwords typed by anybody who knows the username must not end the
-- person's sessions. Returns the account, its roles, the session's id (a change of one's own password ends the other
-- sessions, not this one) and must_change_password (until it is changed, the API allows only the change, who am I and
-- signing out).
-- While an owner acts as another account (app.session_act_as), the account and roles are that account's and acted_by is
-- the owner; otherwise acted_by is NULL. Everything that keeps the session alive is the owner's: the other account may be
-- blocked or past its employment. Its temporary password does not stop the owner (must_change_password 0). An owner who
-- is no longer an owner is themself again.
CREATE OR ALTER PROCEDURE app.session_check
    @key_hash binary(32),
    @max_age_minutes int = 480,
    @idle_minutes int = 30
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();
    DECLARE @today date = (SELECT today FROM app.company_today());
    DECLARE @session_id bigint, @account_id bigint, @last_used_at datetime2(3), @must_change_password bit,
            @acting_as bigint;

    SELECT @session_id = s.id, @account_id = s.account_id, @last_used_at = s.last_used_at,
           @must_change_password = a.must_change_password, @acting_as = s.acting_as_account_id
    FROM app.sessions AS s
    JOIN app.accounts AS a ON a.id = s.account_id
    LEFT JOIN app.employees AS e ON e.id = a.employee_id
    WHERE s.key_hash = @key_hash
      AND s.ended_at IS NULL
      AND s.started_at > DATEADD(MINUTE, -@max_age_minutes, @now)
      AND s.last_used_at > DATEADD(MINUTE, -@idle_minutes, @now)
      AND a.status = 'active'
      AND (e.employed_to IS NULL OR e.employed_to >= @today);

    IF @session_id IS NULL
        RETURN; -- no rows: no valid session

    -- Not every click is a write.
    IF @last_used_at < DATEADD(MINUTE, -1, @now)
        UPDATE app.sessions SET last_used_at = @now WHERE id = @session_id;

    DECLARE @acted_by bigint;
    IF @acting_as IS NOT NULL
       AND EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @account_id AND role = 'owner')
    BEGIN
        SET @acted_by = @account_id;
        SET @account_id = @acting_as;
        SET @must_change_password = 0;
    END;

    -- The roles are read on every request, so a change of roles works on the next one (docs/domain.md, Roles).
    SELECT
        @account_id AS account_id,
        (SELECT STRING_AGG(r.role, ',') WITHIN GROUP (ORDER BY r.role)
         FROM app.account_roles AS r
         WHERE r.account_id = @account_id) AS roles,
        @session_id AS session_id,
        @must_change_password AS must_change_password,
        @acted_by AS acted_by;
END;
