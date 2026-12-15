--liquibase formatted sql

--changeset developer:20261215-26-closing-a-project-ends-its-assignments splitStatements:false
--comment: closing a project ends its assignments

-- As changeset 20261215-19, and closing ends the project's assignments on its last day (docs/domain.md, rule 10). A
-- project without a last day gets one when closed: today in Poland, or its first day if it never started. Assignments
-- that start after the last day never happen and are removed; the others end on it at the latest. Hours after the last
-- day (51907) will refuse the close once hours exist.
CREATE OR ALTER PROCEDURE app.project_status_change
    @user_id bigint,
    @code varchar(20),
    @status varchar(20),
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF ISNULL(@status, '') NOT IN ('planned', 'active', 'on_hold', 'closed')
    BEGIN
        SET @problems = (SELECT 51028 AS number, '#/status' AS pointer,
                                N'A project status is planned, active, on_hold or closed.' AS detail FOR JSON PATH);
        RETURN;
    END;

    DECLARE @project_id bigint, @current varchar(20);
    SELECT @project_id = id, @current = status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code;
    IF @current IS NULL
        THROW 51401, N'The project does not exist.', 1;

    IF @current <> @status
       AND NOT EXISTS (
           SELECT 1
           FROM (VALUES ('planned', 'active'), ('active', 'on_hold'), ('on_hold', 'active'),
                        ('planned', 'closed'), ('active', 'closed'), ('on_hold', 'closed')) AS f (from_status, to_status)
           WHERE f.from_status = @current AND f.to_status = @status
       )
    BEGIN
        DECLARE @message nvarchar(200) = CONCAT(N'A project does not go from ', @current, N' to ', @status, N'.');
        THROW 51903, @message, 1;
    END;

    DECLARE @today date = (SELECT today FROM app.company_today());
    UPDATE app.projects
    SET status = @status,
        ends_on = CASE
            WHEN @status <> 'closed' OR ends_on IS NOT NULL THEN ends_on
            WHEN starts_on > @today THEN starts_on
            ELSE @today
        END,
        changed_by = @user_id,
        changed_at = SYSUTCDATETIME()
    WHERE id = @project_id AND status <> @status;
    SET @changed = CAST(@@ROWCOUNT AS bit);

    IF @changed = 1 AND @status = 'closed'
    BEGIN
        DECLARE @ends_on date = (SELECT ends_on FROM app.projects WHERE id = @project_id);

        -- The audit of a deleted row takes changed_by from that row: first write who removes it.
        UPDATE app.assignments SET changed_by = @user_id, changed_at = SYSUTCDATETIME()
        WHERE project_id = @project_id AND starts_on > @ends_on;
        DELETE app.assignments WHERE project_id = @project_id AND starts_on > @ends_on;

        UPDATE app.assignments
        SET ends_on = @ends_on, changed_by = @user_id, changed_at = SYSUTCDATETIME()
        WHERE project_id = @project_id AND ISNULL(ends_on, '9999-12-31') > @ends_on;
    END;

    SET @problems = NULL;
END;
