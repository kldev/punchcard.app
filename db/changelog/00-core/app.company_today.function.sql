--liquibase formatted sql

--changeset developer:app.company_today runOnChange:true splitStatements:false
--comment: company_today (function)

-- Today in the company's time zone (docs/domain.md, Assumptions: one company, one time zone): Poland, with summer time.
-- Every date rule of the database asks this, never the UTC date: employment ends at midnight in Poland, not at 1:00 or
-- 2:00. A table function, so views and inline functions can CROSS JOIN it and the optimizer still inlines it.
CREATE OR ALTER FUNCTION app.company_today()
RETURNS TABLE
AS
RETURN
    SELECT CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Central European Standard Time' AS date) AS today;
