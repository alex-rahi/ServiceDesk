-- Create the ServiceDesk runtime login.
-- The password is supplied at runtime and is not stored in this file:
--
--   sqlcmd -S localhost\SQLEXPRESS -E -v DbPassword="..." -i database/create-runtime-user.sql
--
-- Run the EF migration or database/schema.sql before granting this login.
-- This login can read and write data. It is not a sysadmin.

IF DB_ID(N'ServiceDesk') IS NULL
BEGIN
    CREATE DATABASE ServiceDesk;
END
GO

IF SUSER_ID(N'servicedesk') IS NULL
BEGIN
    CREATE LOGIN servicedesk WITH PASSWORD = N'$(DbPassword)', CHECK_POLICY = ON;
END
GO

USE ServiceDesk;
GO

IF USER_ID(N'servicedesk') IS NULL
BEGIN
    CREATE USER servicedesk FOR LOGIN servicedesk;
END
GO

ALTER ROLE db_datareader ADD MEMBER servicedesk;
ALTER ROLE db_datawriter ADD MEMBER servicedesk;
GO
