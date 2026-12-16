--liquibase formatted sql

--changeset developer:app.month_deciders runOnChange:true splitStatements:false
--comment: who decides about a person's months

-- The accounts that decide about the months of @employee_id now: the account of their supervisor; for a person without
-- one, every active owner but the person themselves (docs/domain.md, who approves a month).
CREATE OR ALTER FUNCTION app.month_deciders (@employee_id bigint)
RETURNS TABLE
AS
RETURN
    SELECT a.id AS account_id
    FROM app.employees AS e
    JOIN app.accounts AS a ON a.employee_id = e.supervisor_id
    WHERE e.id = @employee_id
    UNION
    SELECT r.account_id
    FROM app.employees AS e
    JOIN app.account_roles AS r ON r.role = 'owner'
    JOIN app.accounts AS a ON a.id = r.account_id AND a.status = 'active'
    WHERE e.id = @employee_id AND e.supervisor_id IS NULL AND ISNULL(a.employee_id, -1) <> @employee_id;
