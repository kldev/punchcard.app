--liquibase formatted sql

--changeset developer:app.notify_assignment runOnChange:true splitStatements:false
--comment: notifications of an assignment change

-- The notification of a change of an assignment, to the person it is for, in the caller's transaction
-- (app.assignment_create, app.assignment_dates_change, app.assignment_delete), after it succeeded. @event: create,
-- dates, delete; @starts_on and @ends_on are the dates it has now (delete: the ones it had). Nobody is told of their
-- own change. Internal: called by procedures that checked @user_id and the rules.
CREATE OR ALTER PROCEDURE app.notify_assignment
    @user_id bigint,
    @event varchar(20),
    @employee_id bigint,
    @project_id bigint,
    @starts_on date,
    @ends_on date = NULL
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    DECLARE @account bigint = (SELECT id FROM app.accounts WHERE employee_id = @employee_id);
    IF @account IS NULL OR @account = @user_id
        RETURN;

    DECLARE @project nvarchar(300) = (SELECT CONCAT(code, N' ', name) FROM app.projects WHERE id = @project_id);
    DECLARE @dates nvarchar(60) = CONCAT(
        FORMAT(@starts_on, 'd MMM yyyy', 'en-GB'), N' - ', ISNULL(FORMAT(@ends_on, 'd MMM yyyy', 'en-GB'), N'open end')
    );
    DECLARE @title nvarchar(200) = CASE @event
        WHEN 'create' THEN CONCAT(N'You are on ', @project)
        WHEN 'dates' THEN CONCAT(N'Your assignment to ', @project, N' changed')
        WHEN 'delete' THEN CONCAT(N'Your assignment to ', @project, N' was removed')
    END;
    IF @title IS NULL
        RETURN;

    INSERT app.notifications (account_id, kind, title, detail, link, created_by)
    VALUES (@account, 'assignment', @title, @dates, '/week', @user_id);
END;
