param([string]$SaverPath = "$PSScriptRoot/../publish/AnisonIdle.scr", [int]$TimeoutSeconds = 300)
$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $SaverPath).Path
if ($TimeoutSeconds -lt 60) { throw 'El tiempo debe ser al menos 60 segundos.' }
$key = 'HKCU:\Control Panel\Desktop'
$backup = Join-Path (Split-Path $resolved) 'screensaver-backup.json'
if (!(Test-Path -LiteralPath $backup)) {
    $old = Get-ItemProperty $key
    @{ Saver = $old.'SCRNSAVE.EXE'; Active = $old.ScreenSaveActive; Timeout = $old.ScreenSaveTimeOut } | ConvertTo-Json | Set-Content -LiteralPath $backup
}
Set-ItemProperty $key -Name 'SCRNSAVE.EXE' -Value $resolved
Set-ItemProperty $key -Name ScreenSaveActive -Value '1'
Set-ItemProperty $key -Name ScreenSaveTimeOut -Value "$TimeoutSeconds"
Start-Process rundll32.exe -ArgumentList 'shell32.dll,Control_RunDLL desk.cpl,,1'

