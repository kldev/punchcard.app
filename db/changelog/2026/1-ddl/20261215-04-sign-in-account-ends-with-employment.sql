--liquibase formatted sql

--changeset developer:20261215-04-sign-in-account-ends-with-employment splitStatements:false
--comment: sign in account ends with employment


-- As changeset 13, with the end of employment (docs/domain.md, Account: ending employment blocks the account on the day
-- after the last day). status is what signing in may use: 'blocked' also when the employment ended, so .NET needs no
-- change. The day is the UTC date, as every date the database computes. The system account has no employee.
CREATE OR ALTER FUNCTION app.sign_in_account(@username nvarchar(100))
RETURNS TABLE
AS
RETURN
    SELECT
        a.id,
        a.password_hash,
        CASE
            WHEN e.employed_to < CAST(SYSUTCDATETIME() AS date) THEN CAST('blocked' AS varchar(100))
            ELSE a.status
        END AS status,
        a.locked_until
    FROM app.accounts AS a
    LEFT JOIN app.employees AS e ON e.id = a.employee_id
    WHERE a.username = @username;
