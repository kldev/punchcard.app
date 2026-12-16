--liquibase formatted sql

--changeset developer:app.month_act runOnChange:true splitStatements:false
--comment: month_act (procedure)

-- Takes an action on a month (docs/domain-library.md, Month action): the one place of the rules of the months, called
-- by a procedure for every action (app.month_send, app.month_take_back, ...), which names it in @action. @month is any day of the month.
-- @row_version is the version the person saw (NULL for a month without a row: it is draft); after the call, the new one.
-- @comment comes with the action; trimmed, empty is none.
-- Refused, in this order:
--   1. the request, all problems at once: 51040 (a month is sent on its last day or later), 51044 (a comment has 1 to
--      2 000 characters);
--   2. 51404 (the account has no employee);
--   3. 51902 (the action is not allowed in the current status, or the version is not the one the person saw);
--   4. 51041 (a month is sent only with more than zero hours).
-- The month row is locked (UPDLOCK, HOLDLOCK) as app.hours_week_save locks it, so a save and an action on the same
-- month wait for each other: hours never land in a month that was just sent. The status and the comment are written in
-- the caller's transaction.
CREATE OR ALTER PROCEDURE app.month_act
    @user_id bigint,
    @action varchar(20),
    @month date,
    @row_version binary(8) = NULL OUTPUT,
    @comment nvarchar(max) = NULL,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    -- From, to: the flow of a month.
    DECLARE @flow TABLE (action varchar(20) NOT NULL, from_status varchar(20) NOT NULL, to_status varchar(20) NOT NULL);
    INSERT @flow (action, from_status, to_status)
    VALUES ('send', 'draft', 'submitted'), ('send', 'returned', 'submitted'),
           ('take_back', 'submitted', 'draft');

    IF NOT EXISTS (SELECT 1 FROM @flow WHERE action = @action)
        THROW 50009, N'There is no such month action.', 1;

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
            SELECT 51044, '#/comment', N'A comment has 1 to 2000 characters.'
            WHERE LEN(@comment) > 2000
        ) AS p
        ORDER BY p.number
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    -- 2. Whose month: the person's own.
    DECLARE @employee_id bigint = (SELECT employee_id FROM app.accounts WHERE id = @user_id);
    IF @employee_id IS NULL
        THROW 51404, N'The account has no employee.', 1;

    -- 3. The status and the version the person saw. No row: a draft month without a version.
    DECLARE @month_id bigint, @status varchar(20) = 'draft', @version binary(8);
    SELECT @month_id = id, @status = status, @version = row_version
    FROM app.months WITH (UPDLOCK, HOLDLOCK)
    WHERE employee_id = @employee_id AND month = @month;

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

    SET @row_version = (SELECT row_version FROM app.months WHERE id = @month_id);
    SET @problems = NULL;
END;
