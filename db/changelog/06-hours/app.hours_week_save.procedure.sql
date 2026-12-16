--liquibase formatted sql

--changeset developer:app.hours_week_save runOnChange:true splitStatements:false
--comment: hours_week_save (procedure)

-- Saves the changed cells of one week of the signed-in person (docs/domain.md, Recording hours). @week is any day of the
-- week, Monday to Sunday. @cells is a JSON list of {projectCode, day, minutes, note, rowVersion}: the total of a cell as
-- typed, 0 clears it; rowVersion is the one the page read, null for an empty cell. A cell equal to what is saved writes
-- nothing, so saving the same week twice changes nothing, whatever its rowVersion.
-- Nothing is written unless every cell passes; the problems come in rounds, each with all of its own, each pointing at
-- its cell (#/cells/<index>):
--   1. the request: 51007 (1 to 200 cells, every day in the week), 51001 (hours), 51002 (a cell twice), 51003 (note),
--      51004 (a future day);
--   2. the stored data, for the changed cells: 51005 (an assignment covers the day), 51006 (the project is active),
--      51009 (employed on the day), 51008 (a day above 24 hours after the save);
--   3. conflicts: 51901 (the month is sent or approved), 51906 (the cell changed since the page read it).
-- A month starts in draft with the first entry. @saved: the person's cells of the week after the save, as @cells.
-- @added, @changed, @removed: how many entries the save inserted, updated and deleted (all 0: nothing changed), for the
-- metrics.
CREATE OR ALTER PROCEDURE app.hours_week_save
    @user_id bigint,
    @week date,
    @cells nvarchar(max),
    @saved nvarchar(max) = NULL OUTPUT,
    @added int = NULL OUTPUT,
    @changed int = NULL OUTPUT,
    @removed int = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    -- Only for oneself: the person comes from the session, never from the request.
    DECLARE @employee_id bigint = (SELECT employee_id FROM app.accounts WHERE id = @user_id);
    IF @employee_id IS NULL
        THROW 51404, N'The account has no employee to record hours for.', 1;

    -- Monday of the week, whatever DATEFIRST is: 1900-01-01 was a Monday.
    SET @week = DATEADD(day, -(DATEDIFF(day, '19000101', @week) % 7), @week);
    DECLARE @sunday date = DATEADD(day, 6, @week);
    DECLARE @today date = (SELECT today FROM app.company_today());

    DECLARE @c TABLE
    (
        idx             int           NOT NULL PRIMARY KEY,
        project_code    varchar(max)  NULL,
        day             date          NULL,
        minutes         int           NULL,
        note            nvarchar(max) NULL,
        row_version     binary(8)     NULL,
        project_id      bigint        NULL,
        current_minutes int           NULL,
        current_note    nvarchar(500) NULL,
        current_version binary(8)     NULL,
        changed         bit           NOT NULL DEFAULT 0
    );

    INSERT @c (idx, project_code, day, minutes, note, row_version)
    SELECT CAST(j.[key] AS int), UPPER(TRIM(c.project_code)), c.day, c.minutes, NULLIF(TRIM(c.note), N''), c.row_version
    FROM OPENJSON(ISNULL(@cells, N'[]')) AS j
    CROSS APPLY OPENJSON(j.value) WITH (
        project_code varchar(max)   '$.projectCode', -- not cut: a too long code finds no project
        day          date           '$.day',
        minutes      int            '$.minutes',
        note         nvarchar(max)  '$.note',
        row_version  varbinary(8)   '$.rowVersion'   -- base64 in JSON
    ) AS c;

    -- 1. The request.
    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT -1 AS idx, 51007 AS number, '#/cells' AS pointer, N'A save has 1 to 200 cells.' AS detail
            WHERE (SELECT COUNT(*) FROM @c) NOT BETWEEN 1 AND 200
            UNION ALL
            SELECT idx, 51007, CONCAT('#/cells/', idx, '/day'),
                   CONCAT(N'The day is not in the week from ', CONVERT(char(10), @week, 23), N' to ', CONVERT(char(10), @sunday, 23), N'.')
            FROM @c WHERE day IS NULL OR day NOT BETWEEN @week AND @sunday
            UNION ALL
            SELECT idx, 51001, CONCAT('#/cells/', idx, '/hours'), N'Hours are from 0 to 24, in steps of 15 minutes.'
            FROM @c WHERE minutes IS NULL OR minutes < 0 OR minutes > 1440 OR minutes % 15 <> 0
            UNION ALL
            SELECT d.idx, 51002, CONCAT('#/cells/', d.idx), N'The cell is in the save more than once.'
            FROM (SELECT idx, COUNT(*) OVER (PARTITION BY project_code, day) AS n FROM @c) AS d
            WHERE d.n > 1
            UNION ALL
            SELECT idx, 51003, CONCAT('#/cells/', idx, '/note'), N'A note has at most 500 characters.'
            FROM @c WHERE LEN(note) > 500
            UNION ALL
            SELECT idx, 51004, CONCAT('#/cells/', idx, '/day'), N'The day is in the future.'
            FROM @c WHERE day > @today
        ) AS p
        ORDER BY p.idx, p.number
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    UPDATE c SET project_id = p.id
    FROM @c AS c JOIN app.projects AS p ON p.code = c.project_code;

    -- The person's week stays as read until the end of the transaction: no other save of it, no other cell of a day
    -- slipping past 24 hours.
    DECLARE @locked int = (
        SELECT COUNT(*) FROM app.hours_entries WITH (UPDLOCK, HOLDLOCK)
        WHERE employee_id = @employee_id AND day BETWEEN @week AND @sunday
    );

    UPDATE c
    SET current_minutes = h.minutes, current_note = h.note, current_version = h.row_version
    FROM @c AS c
    JOIN app.hours_entries AS h ON h.employee_id = @employee_id AND h.project_id = c.project_id AND h.day = c.day;

    UPDATE @c
    SET changed = 1
    WHERE minutes <> ISNULL(current_minutes, 0)
       OR (minutes > 0 AND ISNULL(note, N'') <> ISNULL(current_note, N'') COLLATE Latin1_General_BIN);

    -- 2. The stored data, for the changed cells.
    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT c.idx, 51005 AS number, CONCAT('#/cells/', c.idx) AS pointer,
                   N'You have no assignment to this project on this day.' AS detail
            FROM @c AS c
            WHERE c.changed = 1
              AND NOT EXISTS (
                  SELECT 1 FROM app.assignments AS a WITH (HOLDLOCK)
                  WHERE a.employee_id = @employee_id AND a.project_id = c.project_id
                    AND c.day BETWEEN a.starts_on AND ISNULL(a.ends_on, '9999-12-31')
              )
            UNION ALL
            SELECT c.idx, 51006, CONCAT('#/cells/', c.idx), CONCAT(N'The project is ', p.status, N', not active.')
            FROM @c AS c JOIN app.projects AS p WITH (HOLDLOCK) ON p.id = c.project_id
            WHERE c.changed = 1 AND p.status <> 'active'
            UNION ALL
            SELECT c.idx, 51009, CONCAT('#/cells/', c.idx, '/day'), N'You are not employed on this day.'
            FROM @c AS c JOIN app.employees AS e WITH (HOLDLOCK) ON e.id = @employee_id
            WHERE c.changed = 1 AND (c.day < e.employed_from OR c.day > ISNULL(e.employed_to, '9999-12-31'))
            UNION ALL
            -- One problem a day, at its first changed cell: the total after the save and the one saved now.
            SELECT t.idx, 51008, CONCAT('#/cells/', t.idx, '/hours'),
                   CONCAT(N'All projects of ', CONVERT(char(10), t.day, 23), N' would have ', CAST(t.after_minutes / 60.0 AS decimal(6, 2)),
                          N' hours, above 24; saved now: ', CAST(t.now_minutes / 60.0 AS decimal(6, 2)), N'.')
            FROM (
                SELECT d.day,
                       (SELECT MIN(idx) FROM @c WHERE day = d.day AND changed = 1) AS idx,
                       (SELECT ISNULL(SUM(h.minutes), 0) FROM app.hours_entries AS h
                        WHERE h.employee_id = @employee_id AND h.day = d.day) AS now_minutes,
                       (SELECT ISNULL(SUM(h.minutes), 0) FROM app.hours_entries AS h
                        WHERE h.employee_id = @employee_id AND h.day = d.day
                          AND NOT EXISTS (SELECT 1 FROM @c AS c WHERE c.day = d.day AND c.project_id = h.project_id))
                       + (SELECT SUM(minutes) FROM @c WHERE day = d.day) AS after_minutes
                FROM (SELECT DISTINCT day FROM @c WHERE changed = 1) AS d
            ) AS t
            WHERE t.after_minutes > 1440
        ) AS p
        ORDER BY p.idx, p.number
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    -- 3. Conflicts.
    SET @problems = (
        SELECT number, pointer, detail
        FROM (
            SELECT c.idx, 51901 AS number, CONCAT('#/cells/', c.idx) AS pointer,
                   CONCAT(N'The month is ', m.status, N': its hours do not change.') AS detail
            FROM @c AS c
            JOIN app.months AS m WITH (UPDLOCK, HOLDLOCK)
              ON m.employee_id = @employee_id AND m.month = DATEFROMPARTS(YEAR(c.day), MONTH(c.day), 1)
            WHERE c.changed = 1 AND m.status NOT IN ('draft', 'returned')
            UNION ALL
            SELECT idx, 51906, CONCAT('#/cells/', idx),
                   CONCAT(N'The cell was changed elsewhere since the page read it; saved now: ',
                          CAST(ISNULL(current_minutes, 0) / 60.0 AS decimal(6, 2)), N' hours.')
            FROM @c
            WHERE changed = 1 AND ISNULL(current_version, 0x) <> ISNULL(row_version, 0x)
        ) AS p
        ORDER BY p.idx, p.number
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    INSERT app.months (employee_id, month, changed_by)
    SELECT DISTINCT @employee_id, DATEFROMPARTS(YEAR(c.day), MONTH(c.day), 1), @user_id
    FROM @c AS c
    WHERE c.changed = 1 AND c.minutes > 0
      AND NOT EXISTS (
          SELECT 1 FROM app.months AS m
          WHERE m.employee_id = @employee_id AND m.month = DATEFROMPARTS(YEAR(c.day), MONTH(c.day), 1)
      );

    DECLARE @actions TABLE (action nvarchar(10) NOT NULL);

    -- Every changed cell in one statement. Only the person writes their hours, so a deleted row already names them.
    MERGE app.hours_entries WITH (HOLDLOCK) AS t
    USING (SELECT project_id, day, minutes, note FROM @c WHERE changed = 1) AS s
        ON t.employee_id = @employee_id AND t.project_id = s.project_id AND t.day = s.day
    WHEN MATCHED AND s.minutes = 0 THEN
        DELETE
    WHEN MATCHED THEN
        UPDATE SET minutes = s.minutes, note = s.note, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHEN NOT MATCHED AND s.minutes > 0 THEN
        INSERT (employee_id, project_id, day, minutes, note, changed_by)
        VALUES (@employee_id, s.project_id, s.day, s.minutes, s.note, @user_id)
    OUTPUT $action INTO @actions (action);

    SELECT
        @added = COUNT(CASE WHEN action = 'INSERT' THEN 1 END),
        @changed = COUNT(CASE WHEN action = 'UPDATE' THEN 1 END),
        @removed = COUNT(CASE WHEN action = 'DELETE' THEN 1 END)
    FROM @actions;

    SET @saved = (
        SELECT p.code AS projectCode, h.day, h.minutes, h.note, h.row_version AS rowVersion
        FROM app.hours_entries AS h
        JOIN app.projects AS p ON p.id = h.project_id
        WHERE h.employee_id = @employee_id AND h.day BETWEEN @week AND @sunday
        ORDER BY p.code, h.day
        FOR JSON PATH, INCLUDE_NULL_VALUES
    );
    SET @problems = NULL;
END;
