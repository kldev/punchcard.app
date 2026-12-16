--liquibase formatted sql

--changeset developer:app.audit_change_list runOnChange:true splitStatements:false
--comment: every change of an audited table for reading, with the fields it changed

-- audit.change_log for the owner's Audit screen: who changed the row (changed_by) and the owner who acted as them
-- (acted_by), each as a username and, when the account has one, the employee's name.
-- changed_fields: for an update the columns whose value differs between old_row and new_row (compared byte for byte,
-- so Ada -> ada is a change), by name, joined by ", "; FOR JSON leaves NULL columns out, so a key in only one of the rows
-- changed too. changed_by, changed_at and row_version change with every write and are not listed. NULL for an insert
-- and a delete: the whole row is the change. The rows themselves are not here: this is a list, not the history of one
-- row.
CREATE OR ALTER VIEW app.audit_change_list
AS
SELECT
    c.id,
    c.changed_at,
    c.table_name,
    c.row_id,
    c.action,
    c.changed_by,
    cb.username AS changed_by_username,
    ce.name AS changed_by_name,
    c.acted_by,
    ab.username AS acted_by_username,
    ae.name AS acted_by_name,
    CASE
        WHEN c.action = 'update' THEN (
            SELECT STRING_AGG(CAST(COALESCE(o.[key], n.[key]) AS nvarchar(max)), N', ')
                WITHIN GROUP (ORDER BY COALESCE(n.[key], o.[key]))
            FROM OPENJSON(c.old_row) AS o
            FULL OUTER JOIN OPENJSON(c.new_row) AS n ON n.[key] = o.[key]
            WHERE COALESCE(o.[key], n.[key]) NOT IN (N'changed_by', N'changed_at', N'row_version')
                AND (o.[key] IS NULL OR n.[key] IS NULL OR o.value COLLATE Latin1_General_BIN2 <> n.value COLLATE Latin1_General_BIN2)
        )
    END AS changed_fields
FROM audit.change_log AS c
LEFT JOIN app.accounts AS cb ON cb.id = c.changed_by
LEFT JOIN app.employees AS ce ON ce.id = cb.employee_id
LEFT JOIN app.accounts AS ab ON ab.id = c.acted_by
LEFT JOIN app.employees AS ae ON ae.id = ab.employee_id;
