--liquibase formatted sql

--changeset developer:app.month_comment_add runOnChange:true splitStatements:false
--comment: a comment on a month without an action

-- A comment on a month that changes nothing else (docs/domain.md, Month and comment): a question of the supervisor, an
-- answer of the person, in any status. @employee_id NULL: one's own month. The author is @user_id; @comment_id is
-- the new one. Refused in this order:
--   51044 (1 to 2000 characters, trimmed; empty is no comment);
--   51404 (one's own month, but the account has no employee);
--   51403 (no such month: it starts with its first entry; or the month of a person one may not see: neither the
--          person, nor their current supervisor, nor a manager or an owner - as the month as GetMonth reads it).
-- Nobody changes or deletes a comment, so adding one needs no lock: the month row only has to exist.
CREATE OR ALTER PROCEDURE app.month_comment_add
    @user_id bigint,
    @employee_id bigint = NULL,
    @month date,
    @comment nvarchar(max),
    @comment_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @month = DATEFROMPARTS(YEAR(@month), MONTH(@month), 1);
    SET @comment = NULLIF(TRIM(@comment), N'');

    IF @comment IS NULL OR LEN(@comment) > 2000
    BEGIN
        SET @problems = (
            SELECT 51044 AS number, '#/comment' AS pointer, N'A comment has 1 to 2000 characters.' AS detail
            FOR JSON PATH
        );
        RETURN;
    END;

    DECLARE @me bigint = (SELECT employee_id FROM app.accounts WHERE id = @user_id);
    IF @employee_id IS NULL
    BEGIN
        IF @me IS NULL
            THROW 51404, N'The account has no employee.', 1;
        SET @employee_id = @me;
    END;

    -- Bits, never NULL: a NULL in the condition below would let a refusal through.
    DECLARE @sees bit = IIF(
        @employee_id = @me
        OR EXISTS (SELECT 1 FROM app.employees WHERE id = @employee_id AND supervisor_id = @me)
        OR EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @user_id AND role IN ('owner', 'manager')),
        1, 0);
    DECLARE @month_id bigint = (SELECT id FROM app.months WHERE employee_id = @employee_id AND month = @month);

    IF @month_id IS NULL OR @sees = 0
        THROW 51403, N'The month does not exist, or you may not see it.', 1;

    INSERT app.month_comments (month_id, author_account_id, action, content, created_at)
    VALUES (@month_id, @user_id, NULL, @comment, SYSUTCDATETIME());
    SET @comment_id = SCOPE_IDENTITY();

    -- the other side is told (app.notify_month)
    EXEC app.notify_month @user_id = @user_id, @event = 'comment', @employee_id = @employee_id, @month = @month, @comment = @comment;
END;
