--liquibase formatted sql

--changeset developer:app.accounts_create_test_users runOnChange:true splitStatements:false
--comment: accounts_create_test_users (procedure)

-- Test users user00001..user<count> are employees as every other account (docs/domain.md, Account): each new one gets
-- its own employee, named after the username, employed from 1 January 2026. Creates only the ones missing, so running
-- it again changes nothing. Not a production project.
CREATE OR ALTER PROCEDURE app.accounts_create_test_users
    @user_id bigint,
    @password_hash varchar(255),
    @count int = 10000,
    @created int = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    IF @count IS NULL OR @count NOT BETWEEN 1 AND 99999
        THROW 50004, N'The count of test users is 1 to 99999.', 1;

    DECLARE @missing TABLE (username nvarchar(100) NOT NULL PRIMARY KEY);
    DECLARE @employees TABLE (username nvarchar(100) NOT NULL, employee_id bigint NOT NULL);
    DECLARE @new TABLE (id bigint NOT NULL);

    INSERT @missing (username)
    SELECT n.username
    FROM (
        SELECT CONCAT(N'user', RIGHT(CONCAT('0000', s.value), 5)) AS username
        FROM GENERATE_SERIES(1, @count) AS s
    ) AS n
    WHERE NOT EXISTS (SELECT 1 FROM app.accounts AS a WITH (UPDLOCK, HOLDLOCK) WHERE a.username = n.username);

    -- MERGE, not INSERT: its OUTPUT can name the username next to the new employee id.
    MERGE app.employees AS e
    USING @missing AS m
    ON 1 = 0
    WHEN NOT MATCHED THEN
        INSERT (name, employed_from, changed_by) VALUES (m.username, '20260101', @user_id)
    OUTPUT m.username, inserted.id INTO @employees (username, employee_id);

    INSERT app.accounts (employee_id, username, password_hash, changed_by)
    OUTPUT inserted.id INTO @new (id)
    SELECT e.employee_id, e.username, @password_hash, @user_id
    FROM @employees AS e;

    INSERT app.account_roles (account_id, role, changed_by)
    SELECT id, 'employee', @user_id FROM @new;

    SET @created = (SELECT COUNT(*) FROM @new);
    SET @problems = NULL;
END;
