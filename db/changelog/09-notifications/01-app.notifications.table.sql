--liquibase formatted sql

--changeset developer:01-app.notifications splitStatements:false
--comment: notifications of people

-- What a person is told about (docs/domain-library.md, Notification): an action on their month, a month sent to them
-- to decide, a comment, a change of their assignment. Written by app.notify_month and app.notify_assignment in the
-- transaction of the event, to an account (somebody without one is told nothing), never to the person who acted.
-- The text is written whole when it happens, so a later change of a name does not rewrite what was said. The person
-- marks it read and deletes it; a deleted row is gone. Personal data, not the domain: no changed_by and no audit
-- trigger - every row names who caused it and when, and the procedures that write it are in audit.call_log.
CREATE TABLE app.notifications
(
    id         bigint IDENTITY NOT NULL CONSTRAINT pk_notifications PRIMARY KEY,
    account_id bigint          NOT NULL CONSTRAINT fk_notifications_account REFERENCES app.accounts (id),
    kind       varchar(20)     NOT NULL,
    title      nvarchar(200)   NOT NULL,
    detail     nvarchar(2000)  NULL,
    link       varchar(200)    NOT NULL,
    created_at datetime2(3)    NOT NULL CONSTRAINT df_notifications_created_at DEFAULT SYSUTCDATETIME(),
    created_by bigint          NOT NULL CONSTRAINT fk_notifications_created_by REFERENCES app.accounts (id),
    read_at    datetime2(3)    NULL,
    CONSTRAINT ck_notifications_kind CHECK (kind IN ('month', 'assignment'))
);

-- A person's notifications, newest first, and how many are unread.
CREATE INDEX ix_notifications_account ON app.notifications (account_id, created_at DESC, id DESC) INCLUDE (read_at);
