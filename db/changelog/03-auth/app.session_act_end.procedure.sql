--liquibase formatted sql

--changeset developer:app.session_act_end runOnChange:true splitStatements:false
--comment: session_act_end (procedure)

-- The owner stops acting as another account and is themself again from the next request (app.session_act_as).
-- @user_id is the account the session acts as, the person of this request; a session that acts as nobody stays as it
-- is, so a repeat is not an error (@ended = 0). Refused: no session (50010).
CREATE OR ALTER PROCEDURE app.session_act_end
    @user_id bigint,
    @session_id bigint,
    @ended bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;
    IF @session_id IS NULL
        THROW 50010, N'Acting as somebody needs a session.', 1;

    UPDATE app.sessions
    SET acting_as_account_id = NULL
    WHERE id = @session_id AND acting_as_account_id = @user_id AND ended_at IS NULL;
    SET @ended = CAST(@@ROWCOUNT AS bit);

    SET @problems = NULL;
END;
