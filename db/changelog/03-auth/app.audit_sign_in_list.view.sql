--liquibase formatted sql

--changeset developer:app.audit_sign_in_list runOnChange:true splitStatements:false
--comment: every sign-in attempt for the audit, also with an unknown username

-- audit.sign_in_log for the owner's Audit screen: every attempt of every account, and those with an unknown username
-- (account_id, username and employee_name NULL: the log never keeps the typed text). app.sign_in_history stays the
-- history of one account. Signing out is not here: it is the end of a session (app.sessions.ended_at).
CREATE OR ALTER VIEW app.audit_sign_in_list
AS
SELECT
    l.id,
    l.attempted_at,
    l.result,
    l.account_id,
    a.username,
    e.name AS employee_name,
    l.locked_until,
    l.ip_address,
    l.user_agent
FROM audit.sign_in_log AS l
LEFT JOIN app.accounts AS a ON a.id = l.account_id
LEFT JOIN app.employees AS e ON e.id = a.employee_id;
