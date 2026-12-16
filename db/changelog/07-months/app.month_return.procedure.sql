--liquibase formatted sql

--changeset developer:app.month_return runOnChange:true splitStatements:false
--comment: month_return (procedure)

-- The one who decides returns a sent month of @employee_id to be corrected (docs/recording-hours.md, Deciding):
-- submitted -> returned, with a comment that says why; its hours change again, and those saved after the return are
-- marked when the month comes back. @month is any day of the month; @row_version is the version they saw, the new one
-- after the call. Refused: no comment (51042), a comment above 2 000 characters (51044), their own month (51302), a month
-- that does not exist or that they may not see (51403), not the current supervisor, nor an owner for a person without
-- one (51304), a status that does not allow it or an old version (51902). The rules are in app.month_act.
CREATE OR ALTER PROCEDURE app.month_return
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
        @action = 'return',
        @employee_id = @employee_id,
        @month = @month,
        @row_version = @row_version OUTPUT,
        @comment = @comment,
        @problems = @problems OUTPUT;
END;
