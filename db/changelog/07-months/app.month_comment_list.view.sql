--liquibase formatted sql

--changeset developer:app.month_comment_list runOnChange:true splitStatements:false
--comment: comments of months with their authors

-- author_name: the name of the author's employee; an account without one (the system account) shows its username.
CREATE OR ALTER VIEW app.month_comment_list
AS
SELECT
    c.id,
    c.month_id,
    m.employee_id,
    m.month,
    c.author_account_id,
    ISNULL(e.name, a.username) AS author_name,
    c.action,
    c.content,
    c.created_at
FROM app.month_comments AS c
JOIN app.months AS m ON m.id = c.month_id
JOIN app.accounts AS a ON a.id = c.author_account_id
LEFT JOIN app.employees AS e ON e.id = a.employee_id;
