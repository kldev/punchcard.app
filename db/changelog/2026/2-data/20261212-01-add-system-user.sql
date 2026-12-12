--liquibase formatted sql

--changeset developer:20261212-01-add-system-user splitStatements:false
--comment: add system user

if not exists (select 1 from app.accounts where username = 'system')
insert into app.accounts(username) 
    values('system')

--rollback 
