/*
  فقط پیش‌بررسی خواندنی؛ روی اتصال صریح دیتابیس مقصد توسط اپراتور اجرا شود.
  هیچ دادهٔ کاربر، Connection String یا secret خوانده یا چاپ نمی‌شود.
  یک بار با principal استقرار و بار دیگر با principal واقعی Runtime اجرا شود.
*/
SET NOCOUNT ON;
IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 51020, 'Select the explicit application database before preflight.', 1;

SELECT DB_NAME() AS DatabaseName,
       CONVERT(nvarchar(128), SERVERPROPERTY('ProductVersion')) AS SqlServerVersion,
       CONVERT(nvarchar(128), SERVERPROPERTY('ProductLevel')) AS ProductLevel,
       CONVERT(nvarchar(128), SERVERPROPERTY('Edition')) AS Edition,
       compatibility_level AS CompatibilityLevel
FROM sys.databases WHERE database_id = DB_ID();

SELECT name AS SchemaName, USER_NAME(principal_id) AS SchemaOwner FROM sys.schemas
WHERE name IN (N'identity',N'organization',N'guardian',N'academic',N'assessment',
 N'messaging',N'storage',N'notification',N'commerce',N'reports',N'platform',
 N'intelligence',N'knowledge',N'support') ORDER BY name;

SELECT IS_SRVROLEMEMBER(N'sysadmin') AS CurrentLoginIsSysadmin,
       IS_MEMBER(N'db_owner') AS CurrentUserIsDbOwner,
       HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'CONTROL') AS HasDatabaseControl,
       HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER') AS CanAlterDatabase,
       HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'CREATE TABLE') AS CanCreateTable,
       HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER ANY SCHEMA') AS CanAlterAnySchema;

SELECT name AS SchemaName,
       HAS_PERMS_BY_NAME(name,N'SCHEMA',N'SELECT') AS CanSelect,
       HAS_PERMS_BY_NAME(name,N'SCHEMA',N'INSERT') AS CanInsert,
       HAS_PERMS_BY_NAME(name,N'SCHEMA',N'UPDATE') AS CanUpdate,
       HAS_PERMS_BY_NAME(name,N'SCHEMA',N'DELETE') AS CanDelete,
       HAS_PERMS_BY_NAME(name,N'SCHEMA',N'ALTER') AS CanAlterSchema
FROM sys.schemas
WHERE name IN (N'identity',N'organization',N'guardian',N'academic',N'assessment',
 N'messaging',N'storage',N'notification',N'commerce',N'reports',N'platform',
 N'intelligence',N'knowledge',N'support') ORDER BY name;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory',N'U') IS NULL
    SELECT N'MISSING_OR_NOT_VISIBLE' AS MigrationHistoryStatus;
ELSE IF HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory',N'OBJECT',N'SELECT') <> 1
    SELECT N'NOT_READABLE_BY_CURRENT_PRINCIPAL' AS MigrationHistoryStatus;
ELSE
BEGIN
    EXEC sys.sp_executesql N'SELECT COUNT(*) AS MigrationCount, MAX(MigrationId) AS LatestMigration FROM dbo.__EFMigrationsHistory;
        SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;';
END;
