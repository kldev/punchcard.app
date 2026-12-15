--liquibase formatted sql

--changeset developer:app.sign_in_account runOnChange:true splitStatements:false
--comment: sign_in_account (function)

-- Called before there is a person (sign-in), so without @user_id: it takes a username and returns only that account.
-- status is what signing in may use: 'blocked' also when the employment ended (docs/domain.md, Account: ending
-- employment blocks the account on the day after the last day, today in the company's time zone). The system account
-- has no employee.
CREATE OR ALTER FUNCTION app.sign_in_account(@username nvarchar(100))
RETURNS TABLE
AS
RETURN
    SELECT
        a.id,
        a.password_hash,
        CASE WHEN e.employed_to < t.today THEN CAST('blocked' AS varchar(100)) ELSE a.status END AS status,
        a.locked_until
    FROM app.accounts AS a
    CROSS JOIN app.company_today() AS t
    LEFT JOIN app.employees AS e ON e.id = a.employee_id
    WHERE a.username = @username;
