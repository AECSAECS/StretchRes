# Regenerates assets\StretchRes.ico and assets\logo.png from tools\MakeIcon.cs.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $env:TEMP 'StretchResMakeIcon.exe'
& $csc /nologo /optimize+ /r:System.Drawing.dll "/out:$exe" (Join-Path $PSScriptRoot 'MakeIcon.cs')
if ($LASTEXITCODE -ne 0) { throw 'MakeIcon build failed' }
& $exe (Join-Path $root 'assets')
Remove-Item $exe
