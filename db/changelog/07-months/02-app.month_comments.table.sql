--liquibase formatted sql

--changeset developer:02-app.month_comments splitStatements:false
--comment: comments of months

-- What was said about a month (docs/domain.md, Month and comment): written with the action it came with (send,
-- take_back, approve, return, reopen) by the procedures of the months, in the same transaction as the status. Comments
-- are shown in the order they were added and never change, so the table has no changed_by and no audit trigger: every
-- row names its author and its time. The author is an account, as changed_by is everywhere. action stays nullable for
-- a comment without an action, which comes later.
CREATE TABLE app.month_comments
(
    id                bigint IDENTITY NOT NULL CONSTRAINT pk_month_comments PRIMARY KEY,
    month_id          bigint          NOT NULL CONSTRAINT fk_month_comments_month REFERENCES app.months (id),
    author_account_id bigint          NOT NULL CONSTRAINT fk_month_comments_author REFERENCES app.accounts (id),
    action            varchar(20)     NULL,
    content           nvarchar(2000)  NOT NULL,
    created_at        datetime2(3)    NOT NULL CONSTRAINT df_month_comments_created_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ck_month_comments_action CHECK (action IN ('send', 'take_back', 'approve', 'return', 'reopen')),
    CONSTRAINT ck_month_comments_content CHECK (LEN(content) BETWEEN 1 AND 2000)
);

-- A month's comments, in the order they were added.
CREATE INDEX ix_month_comments_month ON app.month_comments (month_id, id);
