--liquibase formatted sql

--changeset developer:app.notification_list runOnChange:true splitStatements:false
--comment: notifications for reading

-- Notifications for reading: the API reads those of the signed-in account, newest first.
CREATE OR ALTER VIEW app.notification_list
AS
SELECT id, account_id, kind, title, detail, link, created_at, read_at
FROM app.notifications;
