--liquibase formatted sql

--changeset developer:audit.audit_trigger_create runOnChange:true splitStatements:false
--comment: audit_trigger_create (procedure)

CREATE OR ALTER PROCEDURE audit.audit_trigger_create
    @schema sysname,
    @table sysname
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF OBJECT_ID(QUOTENAME(@schema) + N'.' + QUOTENAME(@table), N'U') IS NULL
        THROW 50002, N'There is no such table.', 1;

    DECLARE @sql nvarchar(max) = N'
CREATE OR ALTER TRIGGER {trigger}
ON {table}
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @old_rows nvarchar(max) = (SELECT * FROM deleted FOR JSON PATH);
    DECLARE @new_rows nvarchar(max) = (SELECT * FROM inserted FOR JSON PATH);

    EXEC audit.change_record @trigger_id = @@PROCID, @old_rows = @old_rows, @new_rows = @new_rows;
END;';

    -- A trigger lives in the schema of its table.
    SET @sql = REPLACE(@sql, N'{trigger}', QUOTENAME(@schema) + N'.' + QUOTENAME(N'tr_' + @table + N'_audit'));
    SET @sql = REPLACE(@sql, N'{table}', QUOTENAME(@schema) + N'.' + QUOTENAME(@table));

    EXEC sys.sp_executesql @sql;
END;
