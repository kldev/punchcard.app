--liquibase formatted sql

--changeset developer:app.sign_in_history runOnChange:true splitStatements:false
--comment: the sign-in attempts of accounts for reading; attempts with an unknown username have no account and are not here

CREATE OR ALTER VIEW app.sign_in_history
AS
SELECT
    l.id,
    l.account_id,
    l.attempted_at,
    l.result,
    l.session_id,
    l.locked_until,
    l.ip_address,
    l.user_agent
FROM audit.sign_in_log AS l
WHERE l.account_id IS NOT NULL;
