--liquibase formatted sql

--changeset developer:app.seed_accounts runOnChange:true splitStatements:false
--comment: accounts the seed creates, with how many there should be and how many there are

-- A new seeded account is one more row in VALUES; the seed (dotnet Punchcard.Api.dll --seed) creates what is missing.
-- kind: 'required' - always created, own password (Seed__Passwords__<username>);
--       'test'     - test employees, created only when Seed__TestPassword is set (never on production).
CREATE OR ALTER FUNCTION app.seed_accounts()
RETURNS TABLE
AS
RETURN
    SELECT
        s.username,
        s.kind,
        s.expected,
        (SELECT COUNT(*) FROM app.accounts AS a WHERE a.username = s.username) AS existing
    FROM (VALUES
        (N'administrator',    'required', 1),
        (N'anna.nowak',       'test',     1),
        (N'jan.kowalski',     'test',     1),
        (N'piotr.wisniewski', 'test',     1)
    ) AS s (username, kind, expected);
