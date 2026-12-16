--liquibase formatted sql

--changeset developer:app.seed_accounts runOnChange:true splitStatements:false
--comment: accounts the seed creates, with how many there should be and how many there are

-- A new seeded account is one more row in VALUES; the seed (dotnet Punchcard.Api.dll --seed) creates what is missing,
-- each with its own password (Seed__Passwords__<username>). Demo data is not here: a seed scenario creates it
-- (Seed__Scenario, src/Punchcard.Api/Seed/Scenarios).
CREATE OR ALTER FUNCTION app.seed_accounts()
RETURNS TABLE
AS
RETURN
    SELECT
        s.username,
        s.expected,
        s.name,
        CAST(s.employed_from AS date) AS employed_from,
        (SELECT COUNT(*) FROM app.accounts AS a WHERE a.username = s.username) AS existing
    FROM (VALUES
        (N'administrator', 1, N'Admin', '20261101')
    ) AS s (username, expected, name, employed_from);
