param([string]$BackupPath = "$PSScriptRoot/../publish/screensaver-backup.json")
$ErrorActionPreference = 'Stop'
$old = Get-Content -LiteralPath $BackupPath -Raw | ConvertFrom-Json
$key = 'HKCU:\Control Panel\Desktop'
foreach ($pair in @(@('SCRNSAVE.EXE', $old.Saver), @('ScreenSaveActive', $old.Active), @('ScreenSaveTimeOut', $old.Timeout))) {
    if ($null -eq $pair[1]) { Remove-ItemProperty $key -Name $pair[0] -ErrorAction SilentlyContinue }
    else { Set-ItemProperty $key -Name $pair[0] -Value $pair[1] }
}
Start-Process rundll32.exe -ArgumentList 'shell32.dll,Control_RunDLL desk.cpl,,1'
