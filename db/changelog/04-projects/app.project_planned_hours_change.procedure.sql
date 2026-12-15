--liquibase formatted sql

--changeset developer:app.project_planned_hours_change runOnChange:true splitStatements:false
--comment: project_planned_hours_change (procedure)

-- How many hours a project should take, as whole minutes; NULL when not set (docs/domain.md, Project: a proposal).
-- Not above 0 or not in steps of 15 minutes is 51023. The same number again changes nothing (@changed = 0). Refused: a
-- project that does not exist (51401), a closed project (51912).
CREATE OR ALTER PROCEDURE app.project_planned_hours_change
    @user_id bigint,
    @code varchar(20),
    @planned_minutes int = NULL,
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF @planned_minutes <= 0 OR @planned_minutes % 15 <> 0
    BEGIN
        SET @problems = (SELECT 51023 AS number, '#/plannedHours' AS pointer,
                                N'Planned hours are more than 0, in steps of 15 minutes.' AS detail FOR JSON PATH);
        RETURN;
    END;

    DECLARE @status varchar(20) = (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code);
    IF @status IS NULL
        THROW 51401, N'The project does not exist.', 1;
    IF @status = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    UPDATE app.projects
    SET planned_minutes = @planned_minutes, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE code = @code
      AND EXISTS (SELECT planned_minutes EXCEPT SELECT @planned_minutes);

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
