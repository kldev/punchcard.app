--liquibase formatted sql

--changeset developer:01-system-account splitStatements:false
--comment: the account system

-- The technical account that runs the seed and other work without a request (Security/SystemAccount.cs). It is not a
-- person: no employee, no password, no role.
IF NOT EXISTS (SELECT 1 FROM app.accounts WHERE username = N'system')
    INSERT app.accounts (username) VALUES (N'system');

--rollback DELETE app.accounts WHERE username = N'system';
