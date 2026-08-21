#Requires -Version 5.1

[CmdletBinding()]
param(
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [string]$OutputPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$ProjectPath = (Resolve-Path -LiteralPath $ProjectPath).Path
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $ProjectPath 'release'
}
$OutputPath = [IO.Path]::GetFullPath($OutputPath)
New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$stageRoot = Join-Path $OutputPath ('.staging-' + $stamp)
$desktopName = 'Sub2API-Theme-Desktop-' + $stamp
$remoteName = 'Sub2API-Theme-Remote-Deploy-' + $stamp
$desktopStage = Join-Path $stageRoot $desktopName
$remoteStage = Join-Path $stageRoot $remoteName

if (Test-Path -LiteralPath $stageRoot) {
    throw "临时发布目录已存在，为避免覆盖用户文件而停止：$stageRoot"
}
New-Item -ItemType Directory -Force -Path $desktopStage, $remoteStage | Out-Null

function Copy-SafeTree {
    param(
        [Parameter(Mandatory = $true)][string]$Source,
        [Parameter(Mandatory = $true)][string]$Destination,
        [string[]]$ExcludeNames = @()
    )

    New-Item -ItemType Directory -Force -Path $Destination | Out-Null
    foreach ($item in @(Get-ChildItem -LiteralPath $Source -Force)) {
        if ($ExcludeNames -contains $item.Name) { continue }
        $target = Join-Path $Destination $item.Name
        if ($item.PSIsContainer) {
            Copy-SafeTree -Source $item.FullName -Destination $target -ExcludeNames $ExcludeNames
        } else {
            Copy-Item -LiteralPath $item.FullName -Destination $target -Force
        }
    }
}

function Copy-RootFile {
    param([string]$Name, [string]$Destination)
    $source = Join-Path $ProjectPath $Name
    if (Test-Path -LiteralPath $source) {
        Copy-Item -LiteralPath $source -Destination (Join-Path $Destination $Name) -Force
    }
}

function Copy-SourceBundle {
    param(
        [Parameter(Mandatory = $true)][string]$Destination,
        [switch]$IncludeDesktop
    )

    foreach ($rootName in @('backend', 'frontend', 'docs', 'deploy')) {
        $source = Join-Path $ProjectPath $rootName
        $target = Join-Path $Destination $rootName
        $excludes = @('.git', 'node_modules', 'dist', 'data', 'postgres_data', 'redis_data', '.env')
        if ($rootName -eq 'backend') { $excludes += @('internal/web/dist') }
        Copy-SafeTree -Source $source -Destination $target -ExcludeNames $excludes
    }

    foreach ($rootFile in @('.dockerignore', '.gitattributes', 'LICENSE', 'README.md', 'README_CN.md', 'DEV_GUIDE.md')) {
        Copy-RootFile -Name $rootFile -Destination $Destination
    }

    if ($IncludeDesktop) {
        Copy-SafeTree -Source (Join-Path $ProjectPath 'tools/sub2api-desktop') -Destination (Join-Path $Destination 'tools/sub2api-desktop') -ExcludeNames @('bin', 'obj')
        Copy-RootFile -Name 'docs/STAR_ROUTE_DESKTOP_PACKAGE_CN.md' -Destination $Destination
    } else {
        Copy-RootFile -Name 'docs/STAR_ROUTE_REMOTE_PACKAGE_CN.md' -Destination $Destination
    }
}

Copy-SourceBundle -Destination $desktopStage -IncludeDesktop
Copy-SourceBundle -Destination $remoteStage

$commit = (& git -C $ProjectPath rev-parse HEAD 2>$null).Trim()
if ([string]::IsNullOrWhiteSpace($commit)) { $commit = 'uncommitted' }

foreach ($package in @(
    @{ Name = $desktopName; Path = $desktopStage; Kind = 'Windows Docker 桌面启动器' },
    @{ Name = $remoteName; Path = $remoteStage; Kind = 'Linux Docker Compose 远程部署' }
)) {
    $manifest = [ordered]@{
        product = '星轨漫游 Sub2API 主题版'
        package_type = $package.Kind
        generated_at = (Get-Date).ToUniversalTime().ToString('o')
        source_commit = $commit
        run_mode = 'standard'
        gateway = 'http://127.0.0.1:18473'
        secrets_excluded = $true
        excluded_runtime_data = @('deploy/.env', 'deploy/data', 'deploy/postgres_data', 'deploy/redis_data', '.codex-chrome-test-sessions', '.codex-test-sessions')
    }
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $package.Path 'release-manifest.json') -Encoding UTF8
}

$desktopZip = Join-Path $OutputPath ($desktopName + '.zip')
$remoteZip = Join-Path $OutputPath ($remoteName + '.zip')
Compress-Archive -Path $desktopStage -DestinationPath $desktopZip -CompressionLevel Optimal -Force
Compress-Archive -Path $remoteStage -DestinationPath $remoteZip -CompressionLevel Optimal -Force

foreach ($archive in @($desktopZip, $remoteZip)) {
    $zipEntries = @(Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $stageRoot ('check-' + [IO.Path]::GetFileNameWithoutExtension($archive))) -Force -PassThru)
    if ($zipEntries | Where-Object { $_.Name -eq '.env' -or $_.FullName -match '\\(data|postgres_data|redis_data|\.codex-chrome-test-sessions|\.codex-test-sessions)(\\|$)' }) {
        throw "压缩包安全检查失败，发现运行数据或环境文件：$archive"
    }
}

Remove-Item -LiteralPath $stageRoot -Recurse -Force
Write-Output "桌面端压缩包：$desktopZip"
Write-Output "远程部署压缩包：$remoteZip"
