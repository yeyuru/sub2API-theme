#Requires -Version 5.1

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$DesktopRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectRoot = (Resolve-Path (Join-Path $DesktopRoot '..\..')).Path
$SourcePath = Join-Path $DesktopRoot 'Sub2API.Desktop.cs'
$SourceRoot = Join-Path $DesktopRoot 'src'
$AssetRoot = Join-Path $DesktopRoot 'assets'
$OutputRoot = Join-Path $DesktopRoot 'publish'
$OutputAssetRoot = Join-Path $OutputRoot 'assets'
$OutputPath = Join-Path $OutputRoot 'Sub2API.Desktop.exe'
$IconPath = Join-Path $AssetRoot 'app-icon.ico'
$MascotPath = Join-Path $AssetRoot 'app-icon-256.png'
$CharacterPath = Join-Path $AssetRoot 'character-dashboard.png'
$CompilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path -LiteralPath $CompilerPath)) {
    $CompilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Windows .NET Framework C# compiler not found.'
}
if (-not (Test-Path -LiteralPath $SourcePath)) { throw "Source file not found: $SourcePath" }
if (-not (Test-Path -LiteralPath $IconPath)) { throw "Icon file not found: $IconPath" }
$SourceFiles = @(Get-ChildItem -LiteralPath $SourceRoot -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
if ($SourceFiles.Count -eq 0) { throw "Source directory is empty: $SourceRoot" }

New-Item -ItemType Directory -Force -Path $OutputRoot | Out-Null
New-Item -ItemType Directory -Force -Path $OutputAssetRoot | Out-Null

$frameworkRoot = Split-Path -Parent $CompilerPath
$compilerArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/warn:4',
    ('/out:' + $OutputPath),
    ('/win32icon:' + $IconPath),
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
if ($compiler.ExitCode -ne 0) {
    throw "Desktop build failed with exit code $($compiler.ExitCode)."
}

Copy-Item -LiteralPath $MascotPath -Destination (Join-Path $OutputAssetRoot 'sub2api-mascot.png') -Force
Copy-Item -LiteralPath $CharacterPath -Destination (Join-Path $OutputAssetRoot 'character-blue-moon.png') -Force
Copy-Item -LiteralPath $IconPath -Destination (Join-Path $OutputAssetRoot 'app-icon.ico') -Force
Copy-Item -LiteralPath (Join-Path $AssetRoot 'character-dashboard.png') -Destination (Join-Path $OutputAssetRoot 'character-dashboard.png') -Force
Copy-Item -LiteralPath (Join-Path $AssetRoot 'character-login.png') -Destination (Join-Path $OutputAssetRoot 'character-login.png') -Force
Copy-Item -LiteralPath (Join-Path $AssetRoot 'app-icon-256.png') -Destination (Join-Path $OutputAssetRoot 'app-icon-256.png') -Force

foreach ($BackgroundName in @('background-shell.png', 'background-sidebar.png')) {
    $BackgroundPath = Join-Path $AssetRoot $BackgroundName
    if (Test-Path -LiteralPath $BackgroundPath) {
        Copy-Item -LiteralPath $BackgroundPath -Destination (Join-Path $OutputAssetRoot $BackgroundName) -Force
    }
}

Write-Output "Desktop program generated: $OutputPath"
