--liquibase formatted sql

--changeset developer:audit.call_log_add runOnChange:true splitStatements:false
--comment: call_log_add (procedure)

CREATE OR ALTER PROCEDURE audit.call_log_add
    @user_id bigint,
    @acted_by bigint = NULL,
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

    INSERT audit.call_log
        (user_id, acted_by, procedure_name, parameters, result, error_number, problems, duration_ms, trace_id)
    VALUES (@user_id, @acted_by, @procedure_name, @parameters, @result, @error_number, @problems, @duration_ms, @trace_id);
END;
