--liquibase formatted sql

--changeset developer:20261215-19-project-status-change-procedure splitStatements:false
--comment: project status change procedure

-- Moves a project along its flow (docs/domain-library.md, Project status): planned -> active (start), active <->
-- on_hold, and planned, active or on_hold -> closed; closed is final. The same status again changes nothing
-- (@changed = 0). Refused: an unknown status (51028), a change the flow does not allow (51903), a project that does not
-- exist (51401). Closing will also end the assignments on the project's last day and refuse hours after it (51907),
-- once assignments and hours exist.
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

    DECLARE @current varchar(20) = (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code);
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

    UPDATE app.projects
    SET status = @status, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE code = @code AND status <> @status;

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
