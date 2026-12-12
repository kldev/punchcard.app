--liquibase formatted sql

--changeset developer:20261212-07-call-log-add-procedure splitStatements:false
--comment: call log add procedure

CREATE OR ALTER PROCEDURE call_log_add
    @user_id uniqueidentifier,
    @procedure_name nvarchar(260),
    @parameters nvarchar(max),
    @result varchar(10),
    @error_number int = NULL,
    @problems nvarchar(max) = NULL,
    @duration_ms int,
    @trace_id varchar(55) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    INSERT audit.call_log (user_id, procedure_name, parameters, result, error_number, problems, duration_ms, trace_id)
    VALUES (@user_id, @procedure_name, @parameters, @result, @error_number, @problems, @duration_ms, @trace_id);
END;