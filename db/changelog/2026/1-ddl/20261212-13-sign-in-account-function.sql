--liquibase formatted sql

--changeset developer:20261212-13-sign-in-account-function splitStatements:false
--comment: the account of a username, for checking the password in .NET

-- Called before there is a person (sign-in, the check of every request), so these are the only routines without
-- @user_id. They take a key hash or a username and return only that one account.

CREATE OR ALTER FUNCTION app.sign_in_account(@username nvarchar(100))
RETURNS TABLE
AS
RETURN
    SELECT a.id, a.password_hash, a.status, a.locked_until
    FROM app.accounts AS a
    WHERE a.username = @username;
