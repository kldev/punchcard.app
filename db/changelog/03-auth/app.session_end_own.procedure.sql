--liquibase formatted sql

--changeset developer:app.session_end_own runOnChange:true splitStatements:false
--comment: the signed-in person ends one of their own sessions

-- Signs out one of one's own browsers (My account, Sessions): a session of another account, or one already ended, is
-- 404 (51407), so nobody learns of other people's sessions. Sessions are not audited (see app.sessions).
CREATE OR ALTER PROCEDURE app.session_end_own
    @user_id bigint,
    @session_id bigint,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    UPDATE app.sessions
    SET ended_at = SYSUTCDATETIME()
    WHERE id = @session_id AND account_id = @user_id AND ended_at IS NULL;

    IF @@ROWCOUNT = 0
        THROW 51407, N'The session does not exist.', 1;

    SET @problems = NULL;
END;
