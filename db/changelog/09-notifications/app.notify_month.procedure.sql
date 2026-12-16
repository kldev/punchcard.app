--liquibase formatted sql

--changeset developer:app.notify_month runOnChange:true splitStatements:false
--comment: notifications of a month action or comment

-- The notifications of an action on a month or of a comment, in the caller's transaction (app.month_act,
-- app.month_comment_add), after it succeeded. @event: send (to who decides: app.month_deciders), approve, return, reopen
-- (to the person), comment (to the other side: written by the person, to who decides; by anyone else, to the person).
-- take_back tells nobody. @again: a month sent after a return. @comment goes as the detail. The one who acted
-- (@user_id) is never told. Internal: called by procedures that checked @user_id and the rules.
CREATE OR ALTER PROCEDURE app.notify_month
    @user_id bigint,
    @event varchar(20),
    @employee_id bigint,
    @month date,
    @comment nvarchar(2000) = NULL,
    @again bit = 0
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @event NOT IN ('send', 'approve', 'return', 'reopen', 'comment')
        RETURN;

    DECLARE @month_name nvarchar(40) = FORMAT(@month, 'MMMM yyyy', 'en-US');
    DECLARE @person nvarchar(200) = (SELECT name FROM app.employees WHERE id = @employee_id);
    DECLARE @author nvarchar(200) = (
        SELECT COALESCE(e.name, a.username)
        FROM app.accounts AS a
        LEFT JOIN app.employees AS e ON e.id = a.employee_id
        WHERE a.id = @user_id
    );
    DECLARE @person_account bigint = (SELECT id FROM app.accounts WHERE employee_id = @employee_id);
    DECLARE @by_person bit = IIF(@person_account = @user_id, 1, 0);
    -- to who decides (a sent month, the person's comment) or to the person
    DECLARE @to_deciders bit = IIF(@event = 'send' OR (@event = 'comment' AND @by_person = 1), 1, 0);

    DECLARE @title nvarchar(200) = CASE
        WHEN @event = 'send' THEN CONCAT(@person, N' sent ', @month_name, IIF(@again = 1, N' again', N''))
        WHEN @event = 'approve' THEN CONCAT(@author, N' approved your ', @month_name)
        WHEN @event = 'return' THEN CONCAT(@author, N' returned your ', @month_name)
        WHEN @event = 'reopen' THEN CONCAT(@author, N' reopened your ', @month_name)
        WHEN @to_deciders = 1 THEN CONCAT(@person, N' commented on ', @month_name)
        ELSE CONCAT(@author, N' commented on your ', @month_name)
    END;
    DECLARE @link varchar(200) = IIF(@to_deciders = 1, '/approvals', CONCAT('/months?month=', FORMAT(@month, 'yyyy-MM')));

    INSERT app.notifications (account_id, kind, title, detail, link, created_by)
    SELECT r.account_id, 'month', @title, @comment, @link, @user_id
    FROM (
        SELECT account_id FROM app.month_deciders(@employee_id) WHERE @to_deciders = 1
        UNION
        SELECT @person_account WHERE @to_deciders = 0 AND @person_account IS NOT NULL
    ) AS r
    WHERE r.account_id <> @user_id;
END;
