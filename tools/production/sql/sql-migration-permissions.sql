/*
  قالب SQLCMD؛ DatabaseName و MigrationUser را صریحاً تعیین کنید.
  این User باید مستقل از Runtime، از قبل توسط DBA ساخته شده باشد.
  دسترسی DDL/DML فقط در پنجرهٔ استقرار معتبر است؛ credential آن وارد appsettings نمی‌شود.
*/
USE [$(DatabaseName)];
GO
SET NOCOUNT ON;
IF DB_NAME() <> N'$(DatabaseName)' OR DB_NAME() IN (N'master',N'model',N'msdb',N'tempdb')
    THROW 51010, 'Explicit application database is required.', 1;
IF DATABASE_PRINCIPAL_ID(N'$(MigrationUser)') IS NULL OR N'$(MigrationUser)' IN (N'dbo',N'guest',N'public')
    THROW 51011, 'DBA must pre-create a separate migration database user.', 1;
IF IS_ROLEMEMBER(N'makanapp_runtime',N'$(MigrationUser)') = 1
    THROW 51012, 'Migration and runtime principals must be separate.', 1;
IF IS_ROLEMEMBER(N'db_ddladmin',N'$(MigrationUser)') <> 1 ALTER ROLE [db_ddladmin] ADD MEMBER [$(MigrationUser)];
IF IS_ROLEMEMBER(N'db_datareader',N'$(MigrationUser)') <> 1 ALTER ROLE [db_datareader] ADD MEMBER [$(MigrationUser)];
IF IS_ROLEMEMBER(N'db_datawriter',N'$(MigrationUser)') <> 1 ALTER ROLE [db_datawriter] ADD MEMBER [$(MigrationUser)];
GRANT CREATE SCHEMA TO [$(MigrationUser)];
GRANT CONNECT TO [$(MigrationUser)];
GO
