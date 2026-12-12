--liquibase formatted sql

--changeset developer:20261212-10-get-system-user splitStatements:false
--comment: get system user

CREATE OR ALTER PROCEDURE app.get_system_user
    @user_id bigint = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    SET @user_id = (SELECT a.id FROM app.accounts AS a WHERE a.username = N'system');
END;
