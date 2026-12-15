--liquibase formatted sql

--changeset developer:app.seed_account_roles runOnChange:true splitStatements:false
--comment: roles the seed gives to seeded accounts, beyond employee, with whether the account has them

-- A new seeded role is one more row in VALUES; the seed gives the missing ones. employee every account gets when it is
-- created (app.accounts_create), so it is not listed. account_id is NULL while the account does not exist yet.
CREATE OR ALTER FUNCTION app.seed_account_roles()
RETURNS TABLE
AS
RETURN
    SELECT
        s.username,
        s.role,
        a.id AS account_id,
        CAST(CASE WHEN r.id IS NULL THEN 0 ELSE 1 END AS bit) AS has_role
    FROM (VALUES
        (N'administrator', 'owner'),
        (N'anna.nowak',    'manager')
    ) AS s (username, role)
    LEFT JOIN app.accounts AS a ON a.username = s.username
    LEFT JOIN app.account_roles AS r ON r.account_id = a.id AND r.role = s.role;
