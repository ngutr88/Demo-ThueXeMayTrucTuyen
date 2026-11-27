#requires -Version 7.0
param(
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\publish\MotoRent'),
    [string]$SqlServer = '.\SQLEXPRESS01',
    [int]$Port = 5197,
    [string]$PlaywrightModule = ''
)
$ErrorActionPreference = 'Stop'
$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$repoPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$resultPath = Join-Path $repoPath 'TestResults\browser-acceptance'
New-Item -ItemType Directory -Path $resultPath -Force | Out-Null
$probe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, $Port)
try { $probe.Start() } finally { $probe.Stop() }
$databaseName = 'MotoRent_Browser_' + [Guid]::NewGuid().ToString('N')
$verificationDate = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7)).ToString('yyyy-MM-dd')
$baseUrl = "http://127.0.0.1:$Port"
if (-not $PlaywrightModule) {
    $candidates = @(
        $env:PLAYWRIGHT_MODULE,
        (Join-Path $repoPath 'node_modules\playwright\index.mjs'),
        (Join-Path $env:APPDATA 'npm\node_modules\playwright\index.mjs')
    ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
    if ($candidates.Count -gt 0) {
        $PlaywrightModule = $candidates[0]
    } elseif (Test-Path -LiteralPath (Join-Path $env:USERPROFILE '.cache')) {
        $cached = Get-ChildItem -Path (Join-Path $env:USERPROFILE '.cache') -Filter 'index.mjs' -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -like '*\node_modules\playwright\index.mjs' } |
            Select-Object -ExpandProperty FullName -First 1
        if ($cached) { $PlaywrightModule = $cached }
    }
}
$settings = @{
    ASPNETCORE_ENVIRONMENT = 'Production'; ASPNETCORE_URLS = $baseUrl
    ConnectionStrings__DefaultConnection = "Server=$SqlServer;Database=$databaseName;Trusted_Connection=True;TrustServerCertificate=True"
    Gemini__ApiKey = 'browser-test-only'; Gemini__Endpoint = 'http://127.0.0.1:1'
    Database__InitializeOnly = 'false'; Database__InitializeOnStartup = 'true'
    PLAYWRIGHT_MODULE = $PlaywrightModule; BROWSER_TEST_URL = $baseUrl
    BROWSER_TEST_DATABASE = $databaseName; BROWSER_TEST_SQLSERVER = $SqlServer
}
$backup = @{}; $serverProcess = $null; $testExitCode = 1
try {
    foreach ($name in $settings.Keys) { $backup[$name] = [Environment]::GetEnvironmentVariable($name,'Process'); [Environment]::SetEnvironmentVariable($name,$settings[$name],'Process') }
    $serverProcess = Start-Process -FilePath dotnet -ArgumentList 'MotoRent.Web.dll' -WorkingDirectory $publishPath -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $resultPath 'server.log') -RedirectStandardError (Join-Path $resultPath 'server-error.log')
    $ready = $false
    for ($attempt=0; $attempt -lt 60; $attempt++) {
        if ($serverProcess.HasExited) { throw 'Browser test server exited. See TestResults/browser-acceptance/server.log.' }
        try { $response=Invoke-WebRequest -Uri $baseUrl -TimeoutSec 2; if ($response.StatusCode -eq 200) { $ready=$true; break } } catch { Start-Sleep -Milliseconds 500 }
    }
    if (-not $ready) { throw 'Browser test server did not become ready.' }
    Push-Location $repoPath
    try { & node (Join-Path $PSScriptRoot 'browser-acceptance.mjs'); $testExitCode=$LASTEXITCODE } finally { Pop-Location }
} finally {
    foreach ($name in $backup.Keys) { [Environment]::SetEnvironmentVariable($name,$backup[$name],'Process') }
    if ($null -ne $serverProcess -and -not $serverProcess.HasExited) { $serverProcess.Kill($true); $serverProcess.WaitForExit(10000) | Out-Null }
    if ($databaseName -notmatch '^MotoRent_Browser_[a-f0-9]{32}$') { throw 'Invalid isolated browser test database name.' }
    & sqlcmd -S $SqlServer -E -C -b -d master -Q "IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END;"
    if ($LASTEXITCODE -ne 0) { throw "Cannot remove browser test database $databaseName" }
    $resultFile = Join-Path $resultPath 'results.json'
    if (Test-Path -LiteralPath $resultFile) {
        $result = Get-Content -LiteralPath $resultFile -Raw | ConvertFrom-Json
        # Update only evidence emitted by this database invocation, never a previous run.
        if ($result.databaseName -eq $databaseName) {
            $result | Add-Member -NotePropertyName temporaryDatabaseRemoved -NotePropertyValue $true -Force
            $json = $result | ConvertTo-Json -Depth 10
            [IO.File]::WriteAllText($resultFile, $json, [Text.UTF8Encoding]::new($false))
            [IO.File]::WriteAllText((Join-Path $repoPath "docs\verification\browser-acceptance-$verificationDate.json"), $json, [Text.UTF8Encoding]::new($false))
        }
    }
}
if ($testExitCode -ne 0) { throw 'Browser acceptance failed; inspect TestResults/browser-acceptance/results.json.' }
