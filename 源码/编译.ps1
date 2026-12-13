# 在 Windows PowerShell 5.1 或 PowerShell 7 中运行。仅用系统 .NET Framework 编译，无需联网。
$ErrorActionPreference = 'Stop'
$work = Split-Path -Parent $PSScriptRoot
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$references = foreach ($name in 'Foundation','Globalization','Graphics','Media','Storage') { "/reference:$env:WINDIR\System32\WinMetadata\Windows.$name.winmd" }
$references += foreach ($name in 'System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Collections','System.Threading.Tasks','System.IO','System.Drawing','System.Windows.Forms','System.Core') { "/reference:$name.dll" }
$files=@((Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs').FullName)
$references += "/resource:$work\源码\词库.tsv,terms.tsv"
$dist = Join-Path $work 'DarkSwarm改装汉化-1.3.2'
if (-not (Test-Path -LiteralPath $dist)) { New-Item -ItemType Directory -Path $dist | Out-Null }
& $compiler /nologo /codepage:65001 /optimize+ /platform:x64 /target:winexe "/out:$dist\DarkSwarm改装汉化.exe" @references @files
if ($LASTEXITCODE -ne 0) { throw '编译失败，请先退出正在运行的汉化程序。' }
