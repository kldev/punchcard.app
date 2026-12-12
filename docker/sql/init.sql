SET NOCOUNT ON;

-- Not DB_ID(): in the azure-sql-db-server image it returns NULL for a database that exists.
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'$(DB_NAME)')
BEGIN
    CREATE DATABASE [$(DB_NAME)];
END;
GO