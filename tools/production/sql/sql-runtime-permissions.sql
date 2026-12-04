/*
  قالب SQLCMD؛ فقط پس از تهیه Backup و Migration توسط اپراتور/DBA اجرا شود.
  متغیرها: DatabaseName، RuntimeUser. هیچ Password یا Login فرضی ساخته نمی‌شود.
  DBA باید User مستقلِ همان محیط را از قبل به Login امن آن نگاشت کرده باشد.
  این نقش فقط DML ماژول‌های واقعی و خواندن تاریخچهٔ EF دارد؛ DDL و db_owner ندارد.
*/
USE [$(DatabaseName)];
GO
SET NOCOUNT ON;
IF DB_NAME() <> N'$(DatabaseName)' OR DB_NAME() IN (N'master',N'model',N'msdb',N'tempdb')
    THROW 51000, 'Explicit application database is required.', 1;
IF DATABASE_PRINCIPAL_ID(N'$(RuntimeUser)') IS NULL OR N'$(RuntimeUser)' IN (N'dbo',N'guest',N'public')
    THROW 51001, 'DBA must pre-create a separate runtime database user.', 1;
IF IS_ROLEMEMBER(N'db_owner',N'$(RuntimeUser)') = 1 OR
   IS_ROLEMEMBER(N'db_ddladmin',N'$(RuntimeUser)') = 1 OR
   IS_ROLEMEMBER(N'db_securityadmin',N'$(RuntimeUser)') = 1 OR
   IS_ROLEMEMBER(N'db_datareader',N'$(RuntimeUser)') = 1 OR
   IS_ROLEMEMBER(N'db_datawriter',N'$(RuntimeUser)') = 1
    THROW 51002, 'Runtime user already has a broad fixed role; DBA review is required.', 1;
IF EXISTS (SELECT 1 FROM sys.schemas WHERE principal_id=DATABASE_PRINCIPAL_ID(N'$(RuntimeUser)'))
    THROW 51005, N'هویت Runtime نباید مالک Schema باشد؛ بازبینی مستقل DBA لازم است.', 1;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory',N'U') IS NULL
    THROW 51003, 'Apply reviewed migrations before assigning runtime access.', 1;
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name=N'makanapp_runtime' AND type<>N'R')
    THROW 51006, N'نام نقش Runtime با principal غیرنقش یکسان است؛ DBA باید پیش از اجرا تعارض نام را حل کند.', 1;
IF DATABASE_PRINCIPAL_ID(N'makanapp_runtime') IS NULL CREATE ROLE [makanapp_runtime] AUTHORIZATION [dbo];

DECLARE @schema sysname, @grant nvarchar(max);
DECLARE appSchemas CURSOR LOCAL FAST_FORWARD FOR
SELECT name FROM (VALUES (N'identity'),(N'organization'),(N'guardian'),(N'academic'),(N'assessment'),
 (N'messaging'),(N'storage'),(N'notification'),(N'commerce'),(N'reports'),(N'platform'),
 (N'intelligence'),(N'knowledge'),(N'support')) s(name);
OPEN appSchemas;
FETCH NEXT FROM appSchemas INTO @schema;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF SCHEMA_ID(@schema) IS NULL THROW 51004, 'A required application schema is missing.', 1;
    SET @grant = N'GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::' + QUOTENAME(@schema) + N' TO [makanapp_runtime];';
    EXEC sys.sp_executesql @grant;
    FETCH NEXT FROM appSchemas INTO @schema;
END;
CLOSE appSchemas;
DEALLOCATE appSchemas;
GRANT SELECT ON OBJECT::[dbo].[__EFMigrationsHistory] TO [makanapp_runtime];
GRANT CONNECT TO [$(RuntimeUser)];
IF IS_ROLEMEMBER(N'makanapp_runtime',N'$(RuntimeUser)') <> 1
    ALTER ROLE [makanapp_runtime] ADD MEMBER [$(RuntimeUser)];
GO
/* فقط اعطای نقش محدود، مجوزهای قبلی فرد را حذف نمی‌کند؛ Preflight با هویت Runtime همچنان الزامی است. */
