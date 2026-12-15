--liquibase formatted sql

--changeset developer:app.assignment_problems runOnChange:true splitStatements:false
--comment: assignment_problems (function)

-- What is wrong with an assignment of an employee to a project from @starts_on to @ends_on (NULL: open), as problems:
-- the dates (51022), outside the project or the employment (51024: an open assignment does not fit a project or an
-- employment that ends), overlapping another assignment of the person to the project (51025). @assignment_id is the one
-- being changed, so it does not overlap itself; NULL for a new one. The caller has locked the rows this reads.
CREATE OR ALTER FUNCTION app.assignment_problems(
    @assignment_id bigint,
    @employee_id bigint,
    @project_id bigint,
    @starts_on date,
    @ends_on date
)
RETURNS TABLE
AS
RETURN
    SELECT 51022 AS number, '#/from' AS pointer, N'An assignment has a first day.' AS detail
    WHERE @starts_on IS NULL
    UNION ALL
    SELECT 51022, '#/to', N'The end of an assignment is not before its start.'
    WHERE @ends_on < @starts_on
    UNION ALL
    SELECT 51024, '#/from', CONCAT(N'The assignment starts before the project (', p.starts_on, N').')
    FROM app.projects AS p WHERE p.id = @project_id AND @starts_on < p.starts_on
    UNION ALL
    SELECT 51024, '#/to', CONCAT(N'The assignment ends after the project (', p.ends_on, N').')
    FROM app.projects AS p WHERE p.id = @project_id AND p.ends_on < ISNULL(@ends_on, '9999-12-31')
    UNION ALL
    SELECT 51024, '#/from', CONCAT(N'The assignment starts before the employment (', e.employed_from, N').')
    FROM app.employees AS e WHERE e.id = @employee_id AND @starts_on < e.employed_from
    UNION ALL
    SELECT 51024, '#/to', CONCAT(N'The assignment ends after the employment (', e.employed_to, N').')
    FROM app.employees AS e WHERE e.id = @employee_id AND e.employed_to < ISNULL(@ends_on, '9999-12-31')
    UNION ALL
    SELECT o.number, o.pointer, o.detail
    FROM (
        -- The first overlapping one is enough to say what to fix.
        SELECT TOP (1) 51025 AS number, '#/from' AS pointer,
               CONCAT(N'The person is assigned to the project from ', a.starts_on, N' to ',
                      ISNULL(CONVERT(nvarchar(10), a.ends_on, 23), N'open'), N' already.') AS detail
        FROM app.assignments AS a
        WHERE a.employee_id = @employee_id
          AND a.project_id = @project_id
          AND a.id <> ISNULL(@assignment_id, 0)
          AND @starts_on IS NOT NULL
          AND a.starts_on <= ISNULL(@ends_on, '9999-12-31')
          AND ISNULL(a.ends_on, '9999-12-31') >= @starts_on
        ORDER BY a.starts_on
    ) AS o;
