#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\publish\MotoRent'),
    [string]$DeployDirectory = 'C:\inetpub\wwwroot\MotoRent',
    [string]$Url = 'http://192.168.1.45:8088',
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $PublishDirectory).Path.TrimEnd('\')
$targetRoot = (Resolve-Path -LiteralPath $DeployDirectory).Path.TrimEnd('\')
$allowedRoot = [IO.Path]::GetFullPath('C:\inetpub\wwwroot').TrimEnd('\') + '\'
if (-not $targetRoot.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase)) { throw 'Target must be inside C:\inetpub\wwwroot.' }
$assembly = Join-Path $source 'MotoRent.Web.dll'
if (-not (Test-Path -LiteralPath $assembly)) { throw 'Publish Release before updating IIS.' }
$offline = Join-Path $targetRoot 'app_offline.htm'
if (Test-Path -LiteralPath $offline) { throw 'Existing app_offline.htm belongs to another operation; finish it first.' }

# Require the installed site to keep startup migrations/seed disabled. Never print configuration values.
[xml]$config = Get-Content -LiteralPath (Join-Path $targetRoot 'web.config') -Raw
$envNodes = $config.SelectNodes('//aspNetCore/environmentVariables/environmentVariable')
foreach ($key in @('Database__InitializeOnStartup','Database__InitializeOnly')) {
    $node = @($envNodes | Where-Object { $_.name -eq $key })
    if ($node.Count -ne 1 -or $node[0].value -ne 'false') { throw "Existing $key must be false before an update without database changes." }
}
$hash = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash
$version = (Get-Item -LiteralPath $assembly).VersionInfo.ProductVersion
$files = @(Get-ChildItem -LiteralPath $source -File -Recurse | Where-Object {
    $relative = $_.FullName.Substring($source.Length + 1)
    $relative -ne 'web.config' -and $relative -notlike 'appsettings*.json' -and
    $relative -ne 'app_offline.htm' -and
    -not $relative.StartsWith('wwwroot\uploads\', [StringComparison]::OrdinalIgnoreCase)
})
if (-not $Apply) {
    [pscustomobject]@{mode='Plan'; source=$source; destination=$targetRoot; fileCount=$files.Count; version=$version; sha256=$hash; url=$Url; preserves='web.config, appsettings, uploads, database, app-pool configuration'} | ConvertTo-Json
    return
}
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$runId = [Guid]::NewGuid().ToString('N')
$backupDir = Join-Path $repo "TestResults\iis-update-$runId"
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
$manifest = [Collections.Generic.List[object]]::new()
$ownedOffline = $false
$mutationStarted = $false
$marker = "MotoRent deployment $runId"
function Assert-OwnedOffline {
    if (-not $script:ownedOffline -or -not (Test-Path -LiteralPath $offline) -or
        (Get-Content -LiteralPath $offline -Raw) -notlike "*$marker*") {
        throw 'Offline marker is missing or changed; refusing to modify deployment files.'
    }
}
function Set-Offline {
    if (Test-Path -LiteralPath $offline) { throw 'Another deployment created app_offline.htm.' }
    # CreateNew prevents replacing another operation's marker after the existence check.
    $stream = [IO.File]::Open($offline, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::Read)
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes("<!doctype html><html lang='vi'><meta charset='utf-8'><title>MotoRent</title><p>Đang cập nhật ứng dụng. Vui lòng quay lại sau ít phút.</p><!-- $marker --></html>")
        $stream.Write($bytes, 0, $bytes.Length)
    } finally { $stream.Dispose() }
    $script:ownedOffline = $true
}
function Clear-Offline {
    if ($script:ownedOffline -and (Test-Path -LiteralPath $offline)) {
        if ((Get-Content -LiteralPath $offline -Raw) -notlike "*$marker*") { throw 'Offline marker changed; refusing to remove it.' }
        Remove-Item -LiteralPath $offline
        $script:ownedOffline = $false
    }
}
function Copy-Retry([string]$From, [string]$To) {
    for ($attempt=0; $attempt -lt 30; $attempt++) {
        try { Copy-Item -LiteralPath $From -Destination $To -Force; return }
        catch {
            if (($_.Exception -is [IO.IOException] -or $_.Exception -is [UnauthorizedAccessException]) -and $attempt -lt 29) {
                Start-Sleep -Milliseconds 500
                continue
            }
            throw
        }
    }
}
function Remove-Retry([string]$PathToRemove) {
    for ($attempt=0; $attempt -lt 30; $attempt++) {
        if (-not (Test-Path -LiteralPath $PathToRemove)) { return }
        try { Remove-Item -LiteralPath $PathToRemove -Force; return }
        catch {
            if (($_.Exception -is [IO.IOException] -or $_.Exception -is [UnauthorizedAccessException]) -and $attempt -lt 29) {
                Start-Sleep -Milliseconds 500
                continue
            }
            throw
        }
    }
}
try {
    # Acquire the site marker before taking the snapshot, so another updater cannot
    # copy files while this operation is constructing its rollback backup.
    Set-Offline
    # Backup only files that will be replaced, excluding secrets, logs and customer uploads.
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($source.Length + 1)
        $target = [IO.Path]::GetFullPath((Join-Path $targetRoot $relative))
        if (-not $target.StartsWith($targetRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe target path.' }
        $backup = Join-Path $backupDir $relative
        $existed = Test-Path -LiteralPath $target
        if ($existed) {
            New-Item -ItemType Directory -Path (Split-Path -Parent $backup) -Force | Out-Null
            Copy-Item -LiteralPath $target -Destination $backup
        }
        $manifest.Add([pscustomobject]@{ source=$file.FullName; target=$target; backup=$backup; existed=$existed })
    }
    $manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupDir 'manifest.json') -Encoding utf8
    $mutationStarted = $true
    foreach ($item in $manifest) {
        Assert-OwnedOffline
        New-Item -ItemType Directory -Path (Split-Path -Parent $item.target) -Force | Out-Null
        Copy-Retry $item.source $item.target
    }
    $deployedHash = (Get-FileHash -LiteralPath (Join-Path $targetRoot 'MotoRent.Web.dll')).Hash
    if ($deployedHash -ne $hash) { throw 'Deployed assembly does not match the published assembly.' }
    Clear-Offline
    $response = Invoke-WebRequest -Uri ($Url.TrimEnd('/') + '/') -TimeoutSec 60
    if ($response.StatusCode -ne 200) { throw 'IIS did not return HTTP 200 after update.' }
    $evidence = [ordered]@{ verifiedAt=[DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7)).ToString('o'); version=$version; publishedSha256=$hash; deployedSha256=$deployedHash; homeHttpStatus=$response.StatusCode; url=$Url; backupDirectory=$backupDir; databaseInitialization='Disabled; no migrations or seed run'; configurationAndUploadsPreserved=$true; offlineMarkerRemoved=(-not (Test-Path -LiteralPath $offline)); limitation='Server-local HTTP check; a physical phone on LAN remains a separate acceptance test.' }
    $evidence | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backupDir 'result.json') -Encoding utf8
    $evidence | ConvertTo-Json
} catch {
    $originalError = $_
    if (-not $mutationStarted) {
        Clear-Offline
    } elseif ($ownedOffline) {
        Assert-OwnedOffline
        foreach ($item in $manifest) {
            Assert-OwnedOffline
            if ($item.existed) { Copy-Retry $item.backup $item.target }
            elseif (Test-Path -LiteralPath $item.target) { Remove-Retry $item.target }
        }
        Clear-Offline
    } elseif ($mutationStarted -and -not $ownedOffline) {
        Set-Offline
        foreach ($item in $manifest) {
            Assert-OwnedOffline
            if ($item.existed) { Copy-Retry $item.backup $item.target }
            elseif (Test-Path -LiteralPath $item.target) { Remove-Retry $item.target }
        }
        Clear-Offline
    }
    throw $originalError
}
