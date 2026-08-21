#Requires -Version 5.1

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$DesktopRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$SourceRoot = Join-Path $DesktopRoot 'src'
$TestSource = Join-Path $DesktopRoot 'tests\DesktopSelfTests.cs'
$OutputRoot = Join-Path $DesktopRoot 'tests\bin'
$OutputPath = Join-Path $OutputRoot 'DesktopSelfTests.exe'
$CompilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $CompilerPath)) {
    $CompilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $CompilerPath)) { throw 'C# compiler not found.' }

$SourceFiles = @(Get-ChildItem -LiteralPath $SourceRoot -Filter '*.cs' | Where-Object { $_.Name -ne 'Program.cs' } | Sort-Object Name | ForEach-Object { $_.FullName })
$SourceFiles += $TestSource
New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null

$frameworkRoot = Split-Path -Parent $CompilerPath
$compilerArgs = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize+',
    '/warn:4',
    ('/out:' + $OutputPath),
    ('/reference:' + (Join-Path $frameworkRoot 'System.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.Core.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.Security.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.Web.Extensions.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'WPF\PresentationCore.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'WPF\PresentationFramework.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'WPF\WindowsBase.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.IO.Compression.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.IO.Compression.FileSystem.dll')),
    ('/reference:' + (Join-Path $frameworkRoot 'System.Xaml.dll'))
)
$compilerArgs += $SourceFiles

$compiler = Start-Process -FilePath $CompilerPath -ArgumentList $compilerArgs -Wait -NoNewWindow -PassThru
if ($compiler.ExitCode -ne 0) { throw "Desktop tests failed to compile: $($compiler.ExitCode)" }

& $OutputPath
if ($LASTEXITCODE -ne 0) { throw "Desktop tests failed: $LASTEXITCODE" }
