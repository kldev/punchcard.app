--liquibase formatted sql

--changeset developer:audit.sign_in_log_add runOnChange:true splitStatements:false
--comment: sign_in_log_add (procedure)

-- One sign-in attempt into audit.sign_in_log. Called before there is a person, so without @user_id, like the other
-- sign-in routines.
CREATE OR ALTER PROCEDURE audit.sign_in_log_add
    @account_id bigint,
    @result varchar(20),
    @session_id bigint = NULL,
    @locked_until datetime2(3) = NULL,
    @ip_address varchar(45) = NULL,
    @user_agent nvarchar(200) = NULL,
    @trace_id varchar(55) = NULL
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF (@result = 'unknown_user' AND @account_id IS NOT NULL) OR (@result <> 'unknown_user' AND @account_id IS NULL)
       OR (@result = 'signed_in' AND @session_id IS NULL) OR (@result <> 'signed_in' AND @session_id IS NOT NULL)
        THROW 50007, N'An attempt has an account unless the user is unknown, and a session only when signed in.', 1;

    INSERT audit.sign_in_log (account_id, result, session_id, locked_until, ip_address, user_agent, trace_id)
    VALUES (@account_id, @result, @session_id, @locked_until, @ip_address, @user_agent, @trace_id);
END;
