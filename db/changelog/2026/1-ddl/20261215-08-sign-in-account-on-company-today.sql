--liquibase formatted sql

--changeset developer:20261215-08-sign-in-account-on-company-today splitStatements:false
--comment: sign in account on company today

-- As changeset 20261215-04, with today in the company's time zone (app.company_today) in place of the UTC date.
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
