# Builds dist\DesktopDogSetup-<version>.exe. Needs the .NET SDK and Inno Setup 6.
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 was not found. Get it from https://jrsoftware.org/isinfo.php' }

# Self-contained: .NET is included, so it runs on PCs that don't have it.
if (Test-Path publish) { Remove-Item publish -Recurse -Force }
dotnet publish DesktopDog.csproj -c Release -r win-x64 --self-contained true -o publish -nologo -v q `
    -p:Version=$Version -p:DebugType=none -p:SatelliteResourceLanguages=en
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

& $iscc /Qp "/DAppVersion=$Version" installer\DesktopDog.iss
if ($LASTEXITCODE -ne 0) { throw 'Making the installer failed.' }

$setup = Get-Item "dist\DesktopDogSetup-$Version.exe"
'{0}  ({1:N0} MB)' -f $setup.FullName, ($setup.Length / 1MB)
