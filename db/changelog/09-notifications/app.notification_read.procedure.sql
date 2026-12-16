--liquibase formatted sql

--changeset developer:app.notification_read runOnChange:true splitStatements:false
--comment: a person marks notifications as read

-- The signed-in person marks a notification read (@notification_id), or all of theirs (NULL). One that is not theirs,
-- or does not exist: 51408. Read stays read: marking again changes nothing. Acting as somebody, an owner changes
-- nothing of theirs: the API refuses it first (51310).
CREATE OR ALTER PROCEDURE app.notification_read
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

    UPDATE app.notifications
    SET read_at = SYSUTCDATETIME()
    WHERE account_id = @user_id AND read_at IS NULL AND (@notification_id IS NULL OR id = @notification_id);
    SET @problems = NULL;
END;
