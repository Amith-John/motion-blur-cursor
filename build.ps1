# Builds Blurr.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
# No SDK or Visual Studio needed. Usage:  powershell -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
$out = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $out | Out-Null
& $csc /nologo /target:winexe /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "/win32icon:$(Join-Path $PSScriptRoot 'assets\Blurr.ico')" "/out:$out\Blurr.exe" (Join-Path $PSScriptRoot 'MotionBlurCursor.cs') (Join-Path $PSScriptRoot 'UI.cs')
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built $out\Blurr.exe"
