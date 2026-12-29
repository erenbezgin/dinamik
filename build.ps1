# Builds the app and, when Inno Setup 6 is installed, the installer. Output goes to dist\.
$ErrorActionPreference = 'Stop'
$app = "$PSScriptRoot\dist\app"
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish "$PSScriptRoot\src\Dinamik" -c Release -o $app -nologo -v q
if ($LASTEXITCODE) { throw 'Build failed.' }
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { Write-Warning 'Inno Setup 6 not found, skipping the installer.'; return }
& $iscc /Q "$PSScriptRoot\installer\Dinamik.iss"
if ($LASTEXITCODE) { throw 'Installer failed.' }
Get-ChildItem "$PSScriptRoot\dist\*.exe" | ForEach-Object { "$($_.FullName)  $([math]::Round($_.Length/1MB)) MB" }
