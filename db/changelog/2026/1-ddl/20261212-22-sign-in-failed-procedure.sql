--liquibase formatted sql

--changeset developer:20261212-22-sign-in-failed-procedure splitStatements:false
--comment: sign in failed procedure


-- A wrong password for an account (docs/domain.md: after 5 wrong passwords in a row, signing in waits 15 minutes).
-- Counts the attempt; the attempt that reaches @max_attempts locks signing in for @lock_seconds and starts the count
-- again, so after the lock there are @max_attempts tries again. While locked nothing is counted and the lock does not
-- grow: the API does not call this then, and two attempts at once cannot both pass the WHERE below.
-- Called before there is a person, so without @user_id, like the other sign-in routines.
CREATE OR ALTER PROCEDURE app.sign_in_failed
    @account_id bigint,
    @max_attempts int,
    @lock_seconds int,
    @locked_until datetime2(3) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @account_id IS NULL OR @max_attempts < 1 OR @lock_seconds < 1
        THROW 50006, N'A failed sign-in needs an account, a number of attempts and a lock time.', 1;

    DECLARE @now datetime2(3) = SYSUTCDATETIME();
    DECLARE @result TABLE (locked_until datetime2(3) NULL);

    UPDATE app.accounts
    SET failed_attempts = CASE WHEN failed_attempts + 1 >= @max_attempts THEN 0 ELSE failed_attempts + 1 END,
        locked_until = CASE WHEN failed_attempts + 1 >= @max_attempts
                            THEN DATEADD(SECOND, @lock_seconds, @now) ELSE locked_until END
    OUTPUT inserted.locked_until INTO @result
    WHERE id = @account_id
      AND (locked_until IS NULL OR locked_until <= @now);

    -- Set only when this attempt locked the account.
    SET @locked_until = (SELECT locked_until FROM @result WHERE locked_until > @now);
END;
