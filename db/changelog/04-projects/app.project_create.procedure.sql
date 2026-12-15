--liquibase formatted sql

--changeset developer:app.project_create runOnChange:true splitStatements:false
--comment: project_create (procedure)

-- A new project (docs/domain.md, Project), always planned: it starts with app.project_status_change. Invalid data comes
-- back in @problems, all at once: the code (51020), the name (51021), the end before the start (51022), planned minutes
-- not above 0 or not in steps of 15 (51023). A code that is taken is 51908.
CREATE OR ALTER PROCEDURE app.project_create
    @user_id bigint,
    @code varchar(20),
    @name nvarchar(100),
    @starts_on date,
    @ends_on date = NULL,
    @planned_minutes int = NULL,
    @new_project_id bigint = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @code = UPPER(TRIM(@code));
    SET @name = TRIM(@name);

    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT 51020 AS number, '#/code' AS pointer,
                   N'A code is 2 to 20 upper-case letters, digits or dashes, and starts with a letter.' AS detail
            WHERE @code IS NULL
               OR LEN(@code) < 2
               OR @code COLLATE Latin1_General_BIN NOT LIKE '[A-Z]%'
               OR REPLACE(@code, '-', '') COLLATE Latin1_General_BIN LIKE '%[^A-Z0-9]%'
            UNION ALL
            SELECT 51021, '#/name', N'A name has 1 to 100 characters.'
            WHERE LEN(ISNULL(@name, N'')) = 0
            UNION ALL
            SELECT 51022, '#/startsOn', N'A project has a first day.'
            WHERE @starts_on IS NULL
            UNION ALL
            SELECT 51022, '#/endsOn', N'The end of a project is not before its start.'
            WHERE @ends_on < @starts_on
            UNION ALL
            SELECT 51023, '#/plannedHours', N'Planned hours are more than 0, in steps of 15 minutes.'
            WHERE @planned_minutes <= 0 OR @planned_minutes % 15 <> 0
        ) AS p
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    IF EXISTS (SELECT 1 FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code)
        THROW 51908, N'This project code is already taken.', 1;

    INSERT app.projects (code, name, starts_on, ends_on, planned_minutes, changed_by)
    VALUES (@code, @name, @starts_on, @ends_on, @planned_minutes, @user_id);
    SET @new_project_id = SCOPE_IDENTITY();
    SET @problems = NULL;
END;
