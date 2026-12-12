--liquibase formatted sql

--changeset developer:20261212-09-get-system-user splitStatements:false
--comment: get system user

CREATE OR ALTER PROCEDURE get_system_user
    @user_id bigint = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    SET @user_id = (SELECT a.id FROM accounts AS a WHERE a.username = N'system');
END;
