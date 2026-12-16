--liquibase formatted sql

--changeset developer:app.session_act_as runOnChange:true splitStatements:false
--comment: session_act_as (procedure)

-- An owner starts acting as another account in their session (docs/domain.md, Who may do what): from the next request
-- on, the session's person is that account, with its roles, until app.session_act_end. Any account but one's own, also
-- another owner's, a blocked one or one whose employment ended: that is how an owner closes the month of somebody who
-- left. Unlike the other session routines it has @user_id: the owner is signed in, so the call goes through DbSession
-- and audit.call_log keeps it. Refused: no session (50010), not an owner (51300), the session is not the owner's own or
-- already acts as somebody (51913), oneself (51307), an account that does not exist (51405).
CREATE OR ALTER PROCEDURE app.session_act_as
    @user_id bigint,
    @session_id bigint,
    @account_id bigint,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;
    IF @session_id IS NULL
        THROW 50010, N'Acting as somebody needs a session.', 1;

    IF NOT EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @user_id AND role = 'owner')
        THROW 51300, N'Your roles do not allow this.', 1;

    IF NOT EXISTS (
        SELECT 1 FROM app.sessions WITH (UPDLOCK, HOLDLOCK)
        WHERE id = @session_id AND account_id = @user_id AND ended_at IS NULL AND acting_as_account_id IS NULL
    )
        THROW 51913, N'The session is not yours, or it acts as somebody already: return to yourself first.', 1;

    IF @account_id = @user_id
        THROW 51307, N'Nobody acts as themself.', 1;
    IF NOT EXISTS (SELECT 1 FROM app.accounts WHERE id = @account_id)
        THROW 51405, N'The account does not exist.', 1;

    UPDATE app.sessions SET acting_as_account_id = @account_id WHERE id = @session_id;

    SET @problems = NULL;
END;
