--liquibase formatted sql

--changeset developer:app.month_take_back runOnChange:true splitStatements:false
--comment: month_take_back (procedure)

-- The signed-in person takes back their sent month before anybody decided (docs/domain-library.md, Month action):
-- submitted -> draft, with an optional comment, so its hours can change again. @month is any day of the month;
-- @row_version is the version the person saw, the new one after the call. Refused: a comment above 2 000 characters
-- (51044), a status that does not allow it or an old version (51902). The rules are in app.month_act.
CREATE OR ALTER PROCEDURE app.month_take_back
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
        @action = 'take_back',
        @month = @month,
        @row_version = @row_version OUTPUT,
        @comment = @comment,
        @problems = @problems OUTPUT;
END;
