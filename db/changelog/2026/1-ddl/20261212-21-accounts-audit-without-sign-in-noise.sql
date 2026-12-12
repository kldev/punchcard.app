--liquibase formatted sql

--changeset developer:20261212-21-accounts-audit-without-sign-in-noise splitStatements:false
--comment: accounts audit without sign-in noise


-- The accounts' own audit trigger, in place of the one audit.audit_trigger_create made (changeset 06): every sign-in
-- writes last_sign_in_at and failed_attempts, and the sessions table already records sign-ins. An update that changes
-- nothing but these quiet columns writes no audit entry; inserts, deletes and any other change are recorded as before,
-- with the whole rows. The rows are compared by value without the quiet columns, so a new column of accounts is
-- audited without a change here. Do not call audit.audit_trigger_create for app.accounts again: it would replace this.
CREATE OR ALTER TRIGGER app.tr_accounts_audit
ON app.accounts
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @old_rows nvarchar(max) = (SELECT * FROM deleted FOR JSON PATH);
    DECLARE @new_rows nvarchar(max) = (SELECT * FROM inserted FOR JSON PATH);

    IF @old_rows IS NOT NULL AND @new_rows IS NOT NULL
    BEGIN
        -- Each row as JSON without the quiet columns (JSON_MODIFY with NULL removes a key).
        DECLARE @old_loud TABLE (id bigint PRIMARY KEY, row_json nvarchar(max));
        DECLARE @new_loud TABLE (id bigint PRIMARY KEY, row_json nvarchar(max));

        INSERT @old_loud
        SELECT JSON_VALUE(value, '$.id'),
               JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(value,
                   '$.last_sign_in_at', NULL), '$.failed_attempts', NULL), '$.changed_by', NULL), '$.changed_at', NULL)
        FROM OPENJSON(@old_rows);

        INSERT @new_loud
        SELECT JSON_VALUE(value, '$.id'),
               JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(value,
                   '$.last_sign_in_at', NULL), '$.failed_attempts', NULL), '$.changed_by', NULL), '$.changed_at', NULL)
        FROM OPENJSON(@new_rows);

        -- Only the rows with another change go to the audit.
        DECLARE @changed TABLE (id bigint PRIMARY KEY);
        INSERT @changed
        SELECT n.id FROM @new_loud AS n JOIN @old_loud AS o ON o.id = n.id WHERE o.row_json <> n.row_json;

        IF NOT EXISTS (SELECT 1 FROM @changed)
            RETURN;

        SET @old_rows = (SELECT d.* FROM deleted AS d WHERE d.id IN (SELECT id FROM @changed) FOR JSON PATH);
        SET @new_rows = (SELECT i.* FROM inserted AS i WHERE i.id IN (SELECT id FROM @changed) FOR JSON PATH);
    END;

    EXEC audit.change_record @trigger_id = @@PROCID, @old_rows = @old_rows, @new_rows = @new_rows;
END;
