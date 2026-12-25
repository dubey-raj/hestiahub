/*
HestiaHub SQL Server application login/user setup

Run this entire script in SSMS while connected to the intended application
database. The operator must have permission to create server logins and database
users. The script does not create or modify tables, and it never deletes data.

Set all three variables below before running:
  - @ExpectedDatabase must exactly match the selected database.
  - @LoginName is the SQL login and database user name.
  - @Password is the initial password for a NEW login.

If the server login already exists, this script does not change its password.
Rotate an existing password separately through the approved secret-management
process.

The resulting application identity receives SELECT, INSERT, UPDATE and DELETE
permissions on dbo, plus no schema-management permissions. Keep the password in a
protected deployment secret and place it only in ConnectionStrings__Society:

Server=SERVER_NAME;Database=DATABASE_NAME;User ID=LOGIN_NAME;
Password=PASSWORD;Encrypt=True;TrustServerCertificate=False
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @ExpectedDatabase sysname = N'SET_DATABASE_NAME';
DECLARE @LoginName sysname = N'hestiahub_app';
DECLARE @Password nvarchar(128) = N'SET_A_STRONG_PASSWORD';

IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> @ExpectedDatabase COLLATE Latin1_General_100_BIN2
   OR DATALENGTH(DB_NAME()) <> DATALENGTH(@ExpectedDatabase)
    THROW 51001, 'The selected database does not match @ExpectedDatabase.', 1;
IF DB_ID() <= 4
    THROW 51002, 'Do not create the application identity in a system database.', 1;
IF NULLIF(@LoginName, N'') IS NULL
    THROW 51003, 'Set @LoginName to a non-empty SQL login name.', 1;
IF @Password = N'SET_A_STRONG_PASSWORD'
   OR NULLIF(@Password, N'') IS NULL
    THROW 51004, 'Set @Password before creating the SQL login.', 1;
IF EXISTS (
    SELECT 1
    FROM sys.server_principals
    WHERE [name] = @LoginName
      AND [type] <> 'S')
    THROW 51005, 'The requested login name is already used by a non-SQL principal.', 1;

DECLARE @LoginIdentifier nvarchar(258) = QUOTENAME(@LoginName);
DECLARE @Sql nvarchar(max);
DECLARE @PasswordLiteral nvarchar(400) =
    N'N''' + REPLACE(@Password, N'''', N'''''') + N'''';

IF NOT EXISTS (
    SELECT 1
    FROM sys.server_principals
    WHERE [name] = @LoginName
      AND [type] = 'S')
BEGIN
    SET @Sql = N'CREATE LOGIN ' + @LoginIdentifier +
        N' WITH PASSWORD = ' + @PasswordLiteral + N', DEFAULT_DATABASE = ' +
        QUOTENAME(@ExpectedDatabase) +
        N', CHECK_EXPIRATION = OFF, CHECK_POLICY = ON;';
    EXEC master.sys.sp_executesql @Sql;
END;

IF EXISTS (
    SELECT 1
    FROM sys.database_principals
    WHERE [name] = @LoginName
      AND ([type] <> 'S' OR [sid] <> SUSER_SID(@LoginName)))
    THROW 51007, 'A database principal with the same name cannot be mapped to the SQL login.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM sys.database_principals
    WHERE [name] = @LoginName)
BEGIN
    SET @Sql = N'CREATE USER ' + @LoginIdentifier +
        N' FOR LOGIN ' + @LoginIdentifier +
        N' WITH DEFAULT_SCHEMA = [dbo];';
    EXEC sys.sp_executesql @Sql;
END;

SET @Sql = N'GRANT CONNECT TO ' + @LoginIdentifier + N';';
EXEC sys.sp_executesql @Sql;

SET @Sql = N'GRANT SELECT ON SCHEMA::[dbo] TO ' + @LoginIdentifier + N';';
EXEC sys.sp_executesql @Sql;

SET @Sql = N'GRANT INSERT ON SCHEMA::[dbo] TO ' + @LoginIdentifier + N';';
EXEC sys.sp_executesql @Sql;

SET @Sql = N'GRANT UPDATE ON SCHEMA::[dbo] TO ' + @LoginIdentifier + N';';
EXEC sys.sp_executesql @Sql;

SET @Sql = N'GRANT DELETE ON SCHEMA::[dbo] TO ' + @LoginIdentifier + N';';
EXEC sys.sp_executesql @Sql;

PRINT N'HestiaHub application login and user are configured for database [' +
    @ExpectedDatabase + N'].';
