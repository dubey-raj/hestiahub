/*
HestiaHub first platform administrator setup

Run after sqlserver-setup.sql and sqlserver-seed-master-data.sql. Set every
placeholder below. Generate @PasswordHash using:

  powershell -ExecutionPolicy Bypass -File .\db\New-HestiaHubIdentityPasswordHash.ps1

The password-hash helper does not persist the password. Paste only its resulting
base64 Identity v3 hash into @PasswordHash. Do not place the plaintext password
in this script.

This one-time script refuses to run when any user already exists. It reuses the
PlatformAdministrator role created by the master-data script (or creates it when
the role is missing) and creates the role assignment inside one transaction.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @Email nvarchar(256) = N'admin@smartsocietymanager.com';
DECLARE @NormalizedEmail nvarchar(256);
DECLARE @PasswordHash nvarchar(max) = N'AQAAAAIAAYagAAAAEFtRH8SbaL7f2OjlO1/yHRogQ4jE+OAaZJEm/x5IjrcH0lYUllPze1R/4dN8D+a/BQ==';
DECLARE @UserId uniqueidentifier;
DECLARE @RoleId uniqueidentifier;

SET @Email = NULLIF(LTRIM(RTRIM(@Email)), N'');
SET @NormalizedEmail = UPPER(@Email);
IF @Email IS NULL
   OR @Email = N'SET_ADMINISTRATOR_EMAIL'
   OR LEN(@Email) > 256
   OR @Email LIKE N'% %'
   OR @Email NOT LIKE N'%_@_%._%'
    THROW 52003, 'Set a valid administrator email.', 1;
IF @Email COLLATE Latin1_General_100_BIN2 <> RTRIM(@Email) COLLATE Latin1_General_100_BIN2
    THROW 52004, 'The administrator email cannot contain trailing spaces.', 1;
IF NULLIF(@PasswordHash, N'') IS NULL
   OR @PasswordHash = N'SET_IDENTITY_V3_PASSWORD_HASH'
   OR @PasswordHash NOT LIKE N'AQAAAAIAAYagAAAAE%'
    THROW 52005, 'Set an ASP.NET Core Identity v3 password hash from the supplied helper.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock
        @Resource = N'HestiaHub.InitialPlatformAdmin',
        @LockMode = N'Exclusive',
        @LockOwner = N'Transaction',
        @DbPrincipal = N'public',
        @LockTimeout = 0;
    IF @LockResult < 0
        THROW 52006, 'Another administrator provisioning operation holds the setup lock.', 1;
    IF EXISTS (SELECT 1 FROM [dbo].[AspNetUsers])
        THROW 52007, 'Initial provisioning requires an empty application user database.', 1;
    IF EXISTS (
        SELECT 1 FROM [dbo].[AspNetUsers]
        WHERE [NormalizedEmail] = @NormalizedEmail
          AND DATALENGTH([NormalizedEmail]) = DATALENGTH(@NormalizedEmail))
        THROW 52008, 'The administrator email already exists.', 1;

    SET @UserId = NEWID();
    SELECT @RoleId = [Id]
    FROM [dbo].[AspNetRoles]
    WHERE [NormalizedName] = N'PLATFORMADMINISTRATOR'
      AND DATALENGTH([NormalizedName]) = DATALENGTH(N'PLATFORMADMINISTRATOR');

    IF @RoleId IS NULL
    BEGIN
        SET @RoleId = NEWID();
        INSERT INTO [dbo].[AspNetRoles]
            ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
        VALUES
            (@RoleId, N'PlatformAdministrator', N'PLATFORMADMINISTRATOR',
             CONVERT(nvarchar(36), NEWID()));
    END;

    INSERT INTO [dbo].[AspNetUsers]
        ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail],
         [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp],
         [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd],
         [LockoutEnabled], [AccessFailedCount])
    VALUES
        (@UserId, @Email, @NormalizedEmail, @Email, @NormalizedEmail,
         0, @PasswordHash, CONVERT(nvarchar(36), NEWID()),
         CONVERT(nvarchar(36), NEWID()), NULL, 0, 0, NULL, 1, 0);

    INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
    VALUES (@UserId, @RoleId);

    COMMIT TRANSACTION;
    PRINT N'First platform administrator created for the selected database.';
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
