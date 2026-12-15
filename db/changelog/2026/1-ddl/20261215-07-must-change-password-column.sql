--liquibase formatted sql

--changeset developer:20261215-07-must-change-password-column splitStatements:false
--comment: must change password column

-- Set when an owner gives a temporary password (docs/domain.md, Account): the person may only change it, read who they
-- are and sign out until they do. The accounts' audit trigger records it as any other column.
ALTER TABLE app.accounts
    ADD must_change_password bit NOT NULL CONSTRAINT df_accounts_must_change_password DEFAULT 0;
