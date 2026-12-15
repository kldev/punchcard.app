--liquibase formatted sql

--changeset developer:app.project_rename runOnChange:true splitStatements:false
--comment: project_rename (procedure)

-- A new name of a project (51021). The same name again changes nothing (@changed = 0). Refused: a project that does not
-- exist (51401), a closed project (51912: closed is final, so reports of past periods stay as they were).
CREATE OR ALTER PROCEDURE app.project_rename
    @user_id bigint,
    @code varchar(20),
    @name nvarchar(100),
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @name = TRIM(@name);
    IF LEN(ISNULL(@name, N'')) = 0
    BEGIN
        SET @problems = (SELECT 51021 AS number, '#/name' AS pointer,
                                N'A name has 1 to 100 characters.' AS detail FOR JSON PATH);
        RETURN;
    END;

    DECLARE @status varchar(20) = (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code);
    IF @status IS NULL
        THROW 51401, N'The project does not exist.', 1;
    IF @status = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    -- A binary comparison: a change of letter case only is a change too.
    UPDATE app.projects
    SET name = @name, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE code = @code AND name <> @name COLLATE Latin1_General_BIN;

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
