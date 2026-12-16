--liquibase formatted sql

--changeset developer:app.session_list runOnChange:true splitStatements:false
--comment: open and ended sessions with where they started

-- Sessions with the address and browser of the sign-in that started them (audit.sign_in_log keeps them; the session
-- itself does not). Whether one is still valid also depends on its age and idle time, which the API knows
-- (Session__MaxAge, Session__IdleTimeout).
CREATE OR ALTER VIEW app.session_list
AS
SELECT
    s.id,
    s.account_id,
    s.started_at,
    s.last_used_at,
    s.ended_at,
    s.acting_as_account_id,
    l.ip_address,
    l.user_agent
FROM app.sessions AS s
OUTER APPLY (SELECT TOP (1) x.ip_address, x.user_agent
             FROM audit.sign_in_log AS x
             WHERE x.session_id = s.id
             ORDER BY x.id) AS l;
