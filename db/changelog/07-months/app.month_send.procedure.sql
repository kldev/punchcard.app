--liquibase formatted sql

--changeset developer:app.month_send runOnChange:true splitStatements:false
--comment: month_send (procedure)

-- The signed-in person sends their month for a decision (docs/recording-hours.md, Sending a month): draft or returned
-- -> submitted, with an optional comment. @month is any day of the month; @row_version is the version the person saw
-- (NULL for a month without a row), the new one after the call. Refused: a month before its last day (51040), a comment
-- above 2 000 characters (51044), a status that does not allow it or an old version (51902), a month without hours
-- (51041). From then on its hours do not change (app.hours_week_save, 51901). The rules are in app.month_act.
CREATE OR ALTER PROCEDURE app.month_send
    @user_id bigint,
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
        @action = 'send',
        @month = @month,
        @row_version = @row_version OUTPUT,
        @comment = @comment,
        @problems = @problems OUTPUT;
END;
