param([string]$Output = "$PSScriptRoot/../publish")
$ErrorActionPreference = 'Stop'
dotnet publish "$PSScriptRoot/../src/AnimeScreenSaver/AnimeScreenSaver.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o $Output
if ($LASTEXITCODE -ne 0) { throw 'La publicación ha fallado' }
Copy-Item -LiteralPath "$Output/AnisonIdle.exe" -Destination "$Output/AnisonIdle.scr" -Force
Copy-Item -LiteralPath "$PSScriptRoot/../README.md" -Destination "$Output/README.md" -Force
Copy-Item -LiteralPath "$PSScriptRoot/../THIRD-PARTY-NOTICES.md" -Destination "$Output/THIRD-PARTY-NOTICES.md" -Force
Copy-Item -LiteralPath "$PSScriptRoot/../third-party" -Destination "$Output/third-party" -Recurse -Force
Write-Host "Publicado en $Output. Mantén juntos todos los archivos."



