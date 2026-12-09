# Builds StretchRes.exe (GUI) and StretchResCli.exe (command line) with the C# compiler
# that ships with Windows (.NET Framework 4.x). No SDK or Visual Studio needed.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root = $PSScriptRoot
$out = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
$src = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$common = @('/nologo', '/codepage:65001','/optimize+', '/platform:x64', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll')

$guiSrc = $src | Where-Object { $_ -notmatch 'Cli\.cs$' }
$icon = Join-Path $root 'assets\StretchRes.ico'
& $csc @common /target:winexe "/win32icon:$icon" "/out:$out\StretchRes.exe" $guiSrc
if ($LASTEXITCODE -ne 0) { throw 'GUI build failed' }

$cliSrc = $src | Where-Object { $_ -notmatch '(MainForm|Ui)\.cs$' }
& $csc @common /target:exe /define:CLI "/out:$out\StretchResCli.exe" $cliSrc
if ($LASTEXITCODE -ne 0) { throw 'CLI build failed' }
"Built: $out\StretchRes.exe, $out\StretchResCli.exe"
