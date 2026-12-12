--liquibase formatted sql

--changeset developer:app.account_list runOnChange:true splitStatements:false
--comment: accounts for reading, without the password hash

CREATE OR ALTER VIEW app.account_list
AS
SELECT
    a.id,
    a.username,
    a.status,
    a.failed_attemtps AS failed_attempts,
    a.locked_until,
    a.last_sign_in_at,
    a.changed_at
FROM app.accounts AS a;
