--liquibase formatted sql

--changeset developer:20261212-06-add-changeby-column-to-accounts splitStatements:false
--comment: add changeby column to accounts

alter table accounts 
add changed_by bigint  null;

alter table accounts 
add changed_at  DATETIME2 CONSTRAINT df_accounts_changed_at default SYSUTCDATETIME();

