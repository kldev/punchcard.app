--liquibase formatted sql

--changeset developer:app.month_act runOnChange:true splitStatements:false
--comment: month_act (procedure)

-- Takes an action on a month (docs/domain-library.md, Month action): the one place of the rules of the months, called
-- by the procedure of every action (app.month_send, app.month_take_back, app.month_approve, app.month_return,
-- app.month_reopen), which names it in @action. The person's own actions (send, take_back) act on the month of the
-- signed-in person; a decision (approve, return, reopen) on the month of @employee_id. @month is any day of the month.
-- @row_version is the version the person saw (NULL for a month without a row: it is draft); after the call, the new
-- one. @comment comes with the action; trimmed, empty is none. A return or a reopening sets returned_at: the hours
-- entries saved after it are new to the supervisor.
-- Refused, in this order:
--   0. 51300 (reopening needs the owner role), as the API refuses it before anything else;
--   1. the request, all problems at once: 51040 (a month is sent on its last day or later), 51042 (returning and
--      reopening require a comment), 51044 (a comment has 1 to 2 000 characters);
--   2. whose month: 51404 (an own action of an account without an employee); for a decision, 51302 (nobody decides
--      about their own month), 51403 (the month exists and the person may see it: they supervise the person now, or
--      are a manager or an owner; a former supervisor does not), 51304 (approving and returning: only the current
--      supervisor decides, an owner for people without one);
--   3. 51902 (the action is not allowed in the current status, or the version is not the one the person saw);
--   4. 51041 (a month is sent only with more than zero hours).
-- The month row is locked (UPDLOCK, HOLDLOCK) as app.hours_week_save locks it, so a save and an action on the same
-- month wait for each other: hours never land in a month that was just sent. The employee row is held too, so the
-- supervisor does not change during a decision. The status and the comment are written in the caller's transaction.
CREATE OR ALTER PROCEDURE app.month_act
    @user_id bigint,
    @action varchar(20),
    @employee_id bigint = NULL,
    @month date,
    @row_version binary(8) = NULL OUTPUT,
    @comment nvarchar(max) = NULL,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    -- The flow of a month; decision: taken by the one who decides, otherwise by the person on their own month.
    DECLARE @flow TABLE
    (
        action      varchar(20) NOT NULL,
        from_status varchar(20) NOT NULL,
        to_status   varchar(20) NOT NULL,
        decision    bit         NOT NULL
    );
    INSERT @flow (action, from_status, to_status, decision)
    VALUES ('send', 'draft', 'submitted', 0), ('send', 'returned', 'submitted', 0),
           ('take_back', 'submitted', 'draft', 0),
           ('approve', 'submitted', 'approved', 1),
           ('return', 'submitted', 'returned', 1),
           ('reopen', 'approved', 'returned', 1);

    DECLARE @decision bit = (SELECT MAX(CAST(decision AS int)) FROM @flow WHERE action = @action);
    IF @decision IS NULL
        THROW 50009, N'There is no such month action.', 1;

    -- Bits, never NULL: a NULL in a condition below would let a refusal through.
    DECLARE @owner bit = IIF(EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @user_id AND role = 'owner'), 1, 0);
    DECLARE @manager bit = IIF(EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @user_id AND role = 'manager'), 1, 0);

    -- Reopening is the owner's (capability reopen_month), whatever the month; first, as the API's RequireRole.
    IF @action = 'reopen' AND @owner = 0
        THROW 51300, N'Your roles do not allow this.', 1;

    SET @month = DATEFROMPARTS(YEAR(@month), MONTH(@month), 1);
    SET @comment = NULLIF(TRIM(@comment), N'');
    DECLARE @today date = (SELECT today FROM app.company_today());

    -- 1. The request.
    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51040 AS number, NULL AS pointer,
                   CONCAT(N'A month is sent on its last day or later: from ', CONVERT(char(10), EOMONTH(@month), 23), N'.') AS detail
            WHERE @action = 'send' AND @today < EOMONTH(@month)
            UNION ALL
            SELECT 51042, '#/comment', N'Returning and reopening a month require a comment.'
            WHERE @action IN ('return', 'reopen') AND @comment IS NULL
            UNION ALL
            SELECT 51044, '#/comment', N'A comment has 1 to 2000 characters.'
            WHERE LEN(@comment) > 2000
        ) AS p
        ORDER BY p.number
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    -- 2. Whose month.
    DECLARE @me bigint = (SELECT employee_id FROM app.accounts WHERE id = @user_id);
    IF @decision = 0
    BEGIN
        IF @me IS NULL
            THROW 51404, N'The account has no employee.', 1;
        SET @employee_id = @me;
    END;
    ELSE IF @employee_id = @me
        THROW 51302, N'Nobody decides about their own month.', 1;

    DECLARE @person_exists bit = 0, @supervisor_id bigint;
    SELECT @person_exists = 1, @supervisor_id = supervisor_id
    FROM app.employees WITH (HOLDLOCK)
    WHERE id = @employee_id;

    DECLARE @supervises bit = IIF(@supervisor_id = @me, 1, 0);

    DECLARE @month_id bigint, @status varchar(20) = 'draft', @version binary(8);
    SELECT @month_id = id, @status = status, @version = row_version
    FROM app.months WITH (UPDLOCK, HOLDLOCK)
    WHERE employee_id = @employee_id AND month = @month;

    IF @decision = 1
    BEGIN
        IF @person_exists = 0 OR @month_id IS NULL OR (@supervises = 0 AND @owner = 0 AND @manager = 0)
            THROW 51403, N'The month does not exist, or you may not see it.', 1;
        IF @action <> 'reopen' AND @supervises = 0 AND NOT (@supervisor_id IS NULL AND @owner = 1)
            THROW 51304, N'Only the current supervisor decides; an owner for people without one.', 1;
    END;

    -- 3. The status and the version the person saw. No row: a draft month without a version.
    DECLARE @to_status varchar(20) = (SELECT to_status FROM @flow WHERE action = @action AND from_status = @status);
    IF @to_status IS NULL
    BEGIN
        DECLARE @not_allowed nvarchar(200) = CONCAT(N'The month is ', @status, N': ', @action, N' is not allowed.');
        THROW 51902, @not_allowed, 1;
    END;
    IF ISNULL(@version, 0x) <> ISNULL(@row_version, 0x)
        THROW 51902, N'The month changed since you read it.', 1;

    -- 4. What the action itself needs.
    IF @action = 'send'
       AND NOT EXISTS (
           SELECT 1 FROM app.hours_entries
           WHERE employee_id = @employee_id AND day >= @month AND day < DATEADD(month, 1, @month)
       )
        THROW 51041, N'A month is sent only with more than zero hours.', 1;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();
    UPDATE app.months
    SET status = @to_status,
        status_changed_at = @now,
        returned_at = CASE WHEN @to_status = 'returned' THEN @now ELSE returned_at END,
        changed_by = @user_id,
        changed_at = @now
    WHERE id = @month_id;

    IF @comment IS NOT NULL
        INSERT app.month_comments (month_id, author_account_id, action, content, created_at)
        VALUES (@month_id, @user_id, @action, @comment, @now);

    -- who is told (app.notify_month): a sent month to who decides, a decision to the person; take_back nobody
    DECLARE @again bit = IIF(@status = 'returned', 1, 0);
    EXEC app.notify_month
        @user_id = @user_id,
        @event = @action,
        @employee_id = @employee_id,
        @month = @month,
        @comment = @comment,
        @again = @again;

    SET @row_version = (SELECT row_version FROM app.months WHERE id = @month_id);
    SET @problems = NULL;
END;
