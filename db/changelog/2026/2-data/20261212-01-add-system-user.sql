--liquibase formatted sql

--changeset developer:20261212-01-add-system-user splitStatements:false
--comment: add system user

if not exists (select 1 from accounts where username = 'system')
insert into accounts(username) 
    values('system')

--rollback 
