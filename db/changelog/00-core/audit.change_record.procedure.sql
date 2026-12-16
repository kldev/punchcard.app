--liquibase formatted sql

--changeset developer:audit.change_record runOnChange:true splitStatements:false
--comment: change_record (procedure)

CREATE OR ALTER PROCEDURE audit.change_record
    @trigger_id int,
    @old_rows nvarchar(max),
    @new_rows nvarchar(max)
AS
BEGIN
    SET NOCOUNT ON;

    IF @old_rows IS NULL AND @new_rows IS NULL
        RETURN;

    DECLARE @table nvarchar(260) = (
        SELECT OBJECT_SCHEMA_NAME(tr.parent_id) + N'.' + OBJECT_NAME(tr.parent_id)
        FROM sys.triggers AS tr
        WHERE tr.object_id = @trigger_id
    );
    IF @table IS NULL
        THROW 50003, N'change_record is called only from audit triggers.', 1;

    -- The owner acting as the account of the session, set by the API on the connection (DbSession); NULL otherwise.
    DECLARE @acted_by bigint = TRY_CONVERT(bigint, SESSION_CONTEXT(N'acted_by'));

    INSERT audit.change_log (table_name, row_id, action, old_row, new_row, changed_by, acted_by, changed_at)
    SELECT
        @table,
        COALESCE(n.id, o.id),
        CASE
            WHEN o.id IS NULL THEN 'insert'
            WHEN n.id IS NULL THEN 'delete'
            ELSE 'update'
        END,
        o.row_json,
        n.row_json,
        COALESCE(n.changed_by, o.changed_by),
        @acted_by,
        SYSUTCDATETIME()
    FROM (
        SELECT
            TRY_CONVERT(bigint, JSON_VALUE(j.value, '$.id')) AS id,
            TRY_CONVERT(bigint, JSON_VALUE(j.value, '$.changed_by')) AS changed_by,
            j.value AS row_json
        FROM OPENJSON(@old_rows) AS j
    ) AS o
    FULL OUTER JOIN (
        SELECT
            TRY_CONVERT(bigint, JSON_VALUE(j.value, '$.id')) AS id,
            TRY_CONVERT(bigint, JSON_VALUE(j.value, '$.changed_by')) AS changed_by,
            j.value AS row_json
        FROM OPENJSON(@new_rows) AS j
    ) AS n
        ON n.id = o.id;
END;
