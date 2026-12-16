# فقط برای تست در شبکهٔ محلی ایزوله. دو اسکریپت اصلی بدون ویرایش روی این ماژول اجرا می‌شوند.
$ErrorActionPreference = 'Stop'
$root = $env:MAKAN_TEST_RECOVERY_MODULE
$module = Import-Module -Name $root -Force -PassThru
& $module {
    function script:Get-RecoveryConnection([string]$EnvironmentVariable) {
        if ($EnvironmentVariable -cne 'MAKAN_RECOVERY_CONNECTION') { throw 'نام متغیر بازیابی معتبر نیست.' }
        $sql = [System.Data.SqlClient.SqlConnectionStringBuilder]::new($env:MAKAN_RECOVERY_CONNECTION)
        $port = [uint16]$env:MAKAN_TEST_SQLSERVER_PORT
        if ($port -lt 1024 -or $port -eq 1433 -or $sql.DataSource -cne "tcp:127.0.0.1,$port" -or
            $sql.InitialCatalog -cnotmatch '^MakanApp_Recovery_Source_[a-f0-9]{32}\z' -or
            !$sql.Encrypt -or $sql.PersistSecurityInfo -or $sql.AttachDBFilename -or $sql.FailoverPartner) {
            throw 'اتصال محلی ایزوله لازم است.'
        }
        $check = Invoke-RecoverySql $sql 'master' "SELECT CONVERT(int,SERVERPROPERTY('ProductMajorVersion')) AS Major, CONVERT(nvarchar(128),SERVERPROPERTY('MachineName')) AS HostName, DB_ID(N'MakanApp') AS ProdId, DB_ID(N'MakanApp_Test') AS TestId;"
        $row = $check.Rows[0]
        if ($row.Major -ne 16 -or $row.HostName -cne 'makan-test-sql' -or
            $row.ProdId -isnot [DBNull] -or $row.TestId -isnot [DBNull]) { throw 'نمونهٔ SQL تأیید نشد.' }
        return $sql
    }

    function script:New-RecoveryDirectory([string]$Path, [string]$SqlServiceIdentity) {
        # حجم اختصاصی SQL و SDK بدون دسترسی دیگران. فقط bundle به سرویس SQL نیاز دارد.
        if ($SqlServiceIdentity -and $SqlServiceIdentity -cne 'mssql') { throw 'هویت سرویس مجاز نیست.' }
        if ($Path -cnotmatch '^/tmp/makan-drill/MakanApp_RecoveryDrill_[a-f0-9]{32}/(bundle|restored-files|restored-ring)$' -or
            (Test-Path -LiteralPath $Path)) { throw 'مسیر خارج از تمرین یا از قبل موجود است.' }
        $mode = if ($SqlServiceIdentity) { '770' } else { '700' }
        & mkdir -m $mode -- $Path
        if ($LASTEXITCODE -ne 0) { throw 'ایجاد پوشهٔ محدود انجام نشد.' }
        if ($SqlServiceIdentity) {
            # گروه واقعی SQL را از حجم اختصاصیِ از پیش آماده‌شده می‌گیریم.
            # روی مسیر والد فقط عبور و روی پوشهٔ تازهٔ backup اجازهٔ نوشتن دارد.
            $parent = [IO.Path]::GetDirectoryName($Path)
            & chgrp --reference=/tmp/makan-drill -- $parent $Path
            if ($LASTEXITCODE -ne 0) { throw 'تنظیم گروه ایزولهٔ SQL انجام نشد.' }
        }
    }

    function script:Test-RecoveryOverlap([string]$First, [string]$Second) {
        return $First.Equals($Second, [StringComparison]::OrdinalIgnoreCase) -or
            $First.StartsWith($Second + '/', [StringComparison]::OrdinalIgnoreCase) -or
            $Second.StartsWith($First + '/', [StringComparison]::OrdinalIgnoreCase)
    }

    function script:Resolve-RecoveryKey([string]$Root, [string]$Key) {
        # علاوه بر قواعد میزبان، نام‌های غیرقابل بازیابی در Windows را هم رد می‌کنیم.
        if ([string]::IsNullOrWhiteSpace($Key) -or $Key -match '[\\:*?"<>|\x00-\x1f]|^/|//|(^|/)\.{1,2}(/|$)' -or $Key.EndsWith('/')) {
            throw 'مسیر manifest نامعتبر است.'
        }
        foreach ($segment in $Key.Split('/')) {
            if ($segment -match '[. ]$|^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)') { throw 'نام غیرمجاز است.' }
        }
        $path = Get-RecoveryPath ([IO.Path]::Combine($Root, $Key))
        if (!$path.StartsWith($Root + '/', [StringComparison]::Ordinal)) { throw 'مسیر از ریشه خارج است.' }
        return $path
    }
}
# ارجاع صادرشده هنگام Import ممکن است هنوز به تابع اصلی Windows اشاره کند.
# آزمون مستقیم کلید هم باید همان تابع اعتبارسنجی مورد استفادهٔ عملیات داخلی را ببیند.
function Resolve-RecoveryKey([string]$Root, [string]$Key) {
    & $module { param($Folder, $Relative) Resolve-RecoveryKey $Folder $Relative } $Root $Key
}
Export-ModuleMember -Function Invoke-MakanBackup,Invoke-MakanRestore,Test-RecoveryFiles,Assert-RecoveryTarget,Resolve-RecoveryKey,Get-RecoveryFiles,Get-RecoveryPhase
