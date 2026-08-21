#Requires -Version 5.1

[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$DesktopRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$ProjectRoot = (Resolve-Path (Join-Path $DesktopRoot '..\..')).Path
$ExecutablePath = Join-Path $DesktopRoot 'publish\Sub2API.Desktop.exe'
$IconPath = Join-Path $DesktopRoot 'assets\app-icon.ico'
$DesktopPath = [Environment]::GetFolderPath('Desktop')
$ShortcutPath = Join-Path $DesktopPath 'Sub2API 星轨桌面端.lnk'

if (-not (Test-Path -LiteralPath $ExecutablePath)) {
    throw "找不到桌面程序，请先执行 Build-Sub2APIDesktop.ps1：$ExecutablePath"
}

$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($ShortcutPath)
$shortcut.TargetPath = $ExecutablePath
$shortcut.WorkingDirectory = $ProjectRoot
$shortcut.IconLocation = "$IconPath,0"
$shortcut.Description = 'Sub2API 二次元星轨桌面端'
$shortcut.Save()

[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shortcut)
[void][Runtime.InteropServices.Marshal]::ReleaseComObject($shell)

Write-Output "桌面快捷方式已创建：$ShortcutPath"
