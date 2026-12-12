--liquibase formatted sql

--changeset developer:20261212-17-session-end-procedure splitStatements:false
--comment: sign out: end the session of a key

-- Called before there is a person (sign-in, the check of every request), so these are the only routines without
-- @user_id. They take a key hash or a username and return only that one account.

CREATE OR ALTER PROCEDURE app.session_end
    @key_hash binary(32)
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    UPDATE app.sessions SET ended_at = SYSUTCDATETIME() WHERE key_hash = @key_hash AND ended_at IS NULL;
END;
