--liquibase formatted sql

--changeset developer:20261214-02-add-employee-to-accounts splitStatements:false
--comment: add employee to accounts

-- Every account belongs to an employee, and one employee has one account at most (docs/domain.md, Account). The only
-- exception is the technical account system (2-data), which runs the seed and is not a person. Accounts that exist
-- already get an employee named after the username.

ALTER TABLE app.accounts ADD employee_id bigint NULL CONSTRAINT fk_accounts_employee REFERENCES app.employees (id);

-- The rest uses the new column: SQL Server compiles a batch before it runs it, so it goes through EXEC.
EXEC (N'
DECLARE @pairs TABLE (account_id bigint NOT NULL, employee_id bigint NOT NULL);

MERGE app.employees AS e
USING (
    SELECT id, username, changed_by, CAST(changed_at AS date) AS since
    FROM app.accounts
    WHERE username <> N''system'' AND employee_id IS NULL
) AS a
ON 1 = 0
WHEN NOT MATCHED THEN
    INSERT (name, employed_from, changed_by)
    VALUES (LEFT(a.username, 100), ISNULL(a.since, CAST(SYSUTCDATETIME() AS date)), a.changed_by)
OUTPUT a.id, inserted.id INTO @pairs (account_id, employee_id);

UPDATE a SET employee_id = p.employee_id FROM app.accounts AS a JOIN @pairs AS p ON p.account_id = a.id;

CREATE UNIQUE INDEX ux_accounts_employee ON app.accounts (employee_id) WHERE employee_id IS NOT NULL;

ALTER TABLE app.accounts ADD CONSTRAINT ck_accounts_employee CHECK (employee_id IS NOT NULL OR username = N''system'');
');
