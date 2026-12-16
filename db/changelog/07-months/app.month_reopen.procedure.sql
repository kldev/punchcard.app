--liquibase formatted sql

--changeset developer:app.month_reopen runOnChange:true splitStatements:false
--comment: month_reopen (procedure)

-- An owner reopens an approved month of @employee_id (docs/domain-library.md, Month action): approved -> returned, with
-- a comment that says why; its hours change again, and the person sends it once more. @month is any day of the month;
-- @row_version is the version the owner saw, the new one after the call. Refused: not an owner (51300), no comment
-- (51042), a comment above 2 000 characters (51044), their own month (51302), a month that does not exist (51403), a
-- status that does not allow it or an old version (51902). The rules are in app.month_act.
CREATE OR ALTER PROCEDURE app.month_reopen
    @user_id bigint,
    @employee_id bigint,
    @month date,
    @row_version binary(8) = NULL OUTPUT,
    @comment nvarchar(max) = NULL,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    EXEC app.month_act
        @user_id = @user_id,
        @action = 'reopen',
        @employee_id = @employee_id,
        @month = @month,
        @row_version = @row_version OUTPUT,
        @comment = @comment,
        @problems = @problems OUTPUT;
END;
