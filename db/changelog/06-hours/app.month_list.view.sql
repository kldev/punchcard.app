--liquibase formatted sql

--changeset developer:app.month_list runOnChange:true splitStatements:false
--comment: months of hours with the account of the person

-- A month that is not here has no entries yet and counts as draft.
CREATE OR ALTER VIEW app.month_list
AS
SELECT
    m.id,
    m.employee_id,
    acc.id AS account_id,
    m.month,
    m.status,
    m.row_version,
    m.status_changed_at
FROM app.months AS m
LEFT JOIN app.accounts AS acc ON acc.employee_id = m.employee_id;
