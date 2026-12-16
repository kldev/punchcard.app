--liquibase formatted sql

--changeset developer:app.notification_delete runOnChange:true splitStatements:false
--comment: a person deletes notifications

-- The signed-in person deletes a notification (@notification_id), or all of theirs (NULL); the rows are gone. One that
-- is not theirs, or does not exist: 51408. Acting as somebody, an owner deletes nothing of theirs: the API refuses it
-- first (51310).
CREATE OR ALTER PROCEDURE app.notification_delete
    @user_id bigint,
    @notification_id bigint = NULL,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF @notification_id IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM app.notifications WHERE id = @notification_id AND account_id = @user_id)
        THROW 51408, N'The notification does not exist.', 1;

    DELETE app.notifications
    WHERE account_id = @user_id AND (@notification_id IS NULL OR id = @notification_id);
    SET @problems = NULL;
END;
