#requires -Version 7.0
param(
    [ValidateSet('Live', 'Fallback')][string]$Mode = 'Live',
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\publish\MotoRent'),
    [string]$SqlServer = '.\SQLEXPRESS01',
    [int]$Port = 5196,
    [ValidateRange(0, 60)][int]$LiveRequestIntervalSeconds = 6
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$cases = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'chatbot-evaluation-cases.json') -Raw | ConvertFrom-Json
if ($cases.Count -ne 20) { throw 'Expected exactly 20 CHAT evaluation cases.' }
$appSettings = Get-Content -LiteralPath (Join-Path $projectRoot 'src\MotoRent.Web\appsettings.json') -Raw | ConvertFrom-Json
$geminiConfig = @{}
foreach ($property in $appSettings.Gemini.PSObject.Properties) { $geminiConfig[$property.Name] = $property.Value }
$projectXml = [xml](Get-Content -LiteralPath (Join-Path $projectRoot 'src\MotoRent.Web\MotoRent.Web.csproj') -Raw)
$secretsId = @($projectXml.Project.PropertyGroup.UserSecretsId | Where-Object { $_ })[0]
$secretFile = Join-Path $env:APPDATA "Microsoft\UserSecrets\$secretsId\secrets.json"
if (Test-Path -LiteralPath $secretFile) {
    $secrets = Get-Content -LiteralPath $secretFile -Raw | ConvertFrom-Json
    foreach ($property in $secrets.PSObject.Properties) {
        if ($property.Name.StartsWith('Gemini:')) { $geminiConfig[$property.Name.Substring(7)] = $property.Value }
    }
    if ($secrets.Gemini) {
        foreach ($property in $secrets.Gemini.PSObject.Properties) { $geminiConfig[$property.Name] = $property.Value }
    }
}
foreach ($name in @('ApiKey', 'Model', 'Endpoint', 'TimeoutSeconds', 'MaxQuestionLength', 'MaxRequestsPerMinute')) {
    $environmentValue = [Environment]::GetEnvironmentVariable("Gemini__$name", 'Process')
    if (-not [string]::IsNullOrWhiteSpace($environmentValue)) { $geminiConfig[$name] = $environmentValue }
}
$apiKey = [string]$geminiConfig.ApiKey
$model = [string]$geminiConfig.Model
$endpoint = ([string]$geminiConfig.Endpoint).TrimEnd('/')
$now = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7))
$evidenceDirectory = Join-Path $projectRoot 'docs\verification'
$logDirectory = Join-Path $projectRoot 'TestResults'
New-Item -ItemType Directory -Path $evidenceDirectory, $logDirectory -Force | Out-Null
$evidencePath = Join-Path $evidenceDirectory ("chatbot-{0}-{1}.json" -f $Mode.ToLowerInvariant(), $now.ToString('yyyy-MM-dd'))
$results = [System.Collections.Generic.List[object]]::new()
$businessTables = @('Users', 'VehicleTypes', 'Vehicles', 'RentalOrders', 'Payments', 'HandoverRecords', 'CancelRequests', 'OrderStatusHistories', 'PolicyFaqs')
$evidence = [ordered]@{
    verifiedAt = $now.ToString('o'); mode = $Mode; model = $model; endpoint = $endpoint
    credentialPresent = -not [string]::IsNullOrWhiteSpace($apiKey)
    status = 'Running'; blocker = $null; providerHttpStatus = $null
    liveRequestIntervalSeconds = if ($Mode -eq 'Live') { $LiveRequestIntervalSeconds } else { $null }
    cases = $results; businessDataUnchanged = $null; temporaryDatabaseRemoved = $null
    businessSnapshot = 'SHA-256 of all columns ordered by Id; ChatLogs are intentionally excluded'
    businessTables = $businessTables
    limitation = 'Fallback checks do not measure live Gemini quality. Live answers require rubric review before acceptance.'
}
function Save-Evidence {
    $json = $evidence | ConvertTo-Json -Depth 9
    if (-not [string]::IsNullOrWhiteSpace($apiKey)) { $json = $json.Replace($apiKey, '[REDACTED]') }
    $json = $json -replace 'AIza[0-9A-Za-z_-]{20,}', '[REDACTED]'
    [IO.File]::WriteAllText($evidencePath, $json, [Text.UTF8Encoding]::new($false))
}
function Record-Blocked([string]$Reason) {
    $evidence.status = 'Blocked'
    $evidence.blocker = $Reason
    foreach ($case in $cases) {
        $results.Add([ordered]@{ id = $case.id; question = $case.question; expected = $case.expected; status = 'Blocked'; reply = $null; qualityAssessment = 'Not assessed' })
    }
    Save-Evidence
    Write-Output "Live evaluation blocked: $Reason. Evidence: $evidencePath"
}
if ($Mode -eq 'Live') {
    if ([string]::IsNullOrWhiteSpace($apiKey)) {
        Record-Blocked 'Gemini:ApiKey is not configured in appsettings, project User Secrets or the process environment.'
        exit 2
    }
    # One cheap preflight prevents sending twenty failing requests for an invalid model/key/quota.
    $probeBody = @{ contents = @(@{ parts = @(@{ text = 'Trả lời một từ: OK' }) }); generationConfig = @{ maxOutputTokens = 16 } } | ConvertTo-Json -Depth 5
    try {
        $probe = Invoke-WebRequest -Uri "$endpoint/${model}:generateContent" -Method Post -Headers @{'x-goog-api-key' = $apiKey} -ContentType 'application/json; charset=utf-8' -Body $probeBody -SkipHttpErrorCheck -TimeoutSec 15
        $evidence.providerHttpStatus = [int]$probe.StatusCode
        if ($probe.StatusCode -ne 200) {
            Record-Blocked "Configured provider/model preflight returned HTTP $($probe.StatusCode); model was not substituted."
            exit 2
        }
    } catch {
        Record-Blocked 'Configured provider/model preflight failed due to transport or timeout; model was not substituted.'
        exit 2
    }
}

$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$portProbe = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
try { $portProbe.Start() } finally { $portProbe.Stop() }
$databaseName = 'MotoRent_ChatEval_' + [Guid]::NewGuid().ToString('N')
$baseUrl = "http://127.0.0.1:$Port"
$process = $null
$environmentBackup = @{}
$testEnvironment = @{
    ASPNETCORE_ENVIRONMENT = 'Production'; ASPNETCORE_URLS = $baseUrl
    ConnectionStrings__DefaultConnection = "Server=$SqlServer;Database=$databaseName;Trusted_Connection=True;TrustServerCertificate=True"
    Database__InitializeOnStartup = 'true'; Database__InitializeOnly = 'false'
}
foreach ($name in $geminiConfig.Keys) { $testEnvironment["Gemini__$name"] = [string]$geminiConfig[$name] }
if ($Mode -eq 'Fallback') {
    $testEnvironment.Gemini__ApiKey = 'offline-evaluation-only'
    $testEnvironment.Gemini__Endpoint = 'http://127.0.0.1:1'
}
function Read-BusinessSnapshot {
    # Only hashes leave SQL Server; no customer details or password hashes are copied to evidence.
    $queries = @('SET NOCOUNT ON;')
    foreach ($table in $businessTables) {
        $queries += "SELECT '${table}:' + CONVERT(varchar(64), HASHBYTES('SHA2_256', CONVERT(varbinary(max), (SELECT * FROM [$table] ORDER BY [Id] FOR JSON PATH, INCLUDE_NULL_VALUES))), 2);"
    }
    $value = & sqlcmd -S $SqlServer -E -C -b -d $databaseName -h -1 -W -Q ($queries -join "`n")
    if ($LASTEXITCODE -ne 0) { throw 'Could not read isolated database snapshot.' }
    $hashes = @($value | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($hashes.Count -ne $businessTables.Count) { throw 'Incomplete isolated database snapshot.' }
    return $hashes -join '|'
}
try {
    foreach ($name in $testEnvironment.Keys) {
        $environmentBackup[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $testEnvironment[$name], 'Process')
    }
    $process = Start-Process -FilePath 'dotnet' -ArgumentList 'MotoRent.Web.dll' -WorkingDirectory $publishPath -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $logDirectory 'chatbot-evaluation-server.log') -RedirectStandardError (Join-Path $logDirectory 'chatbot-evaluation-server-error.log')
    foreach ($name in $environmentBackup.Keys) { [Environment]::SetEnvironmentVariable($name, $environmentBackup[$name], 'Process') }
    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($process.HasExited) { throw 'Evaluation server exited before it was ready.' }
        try {
            $page = Invoke-WebRequest -Uri $baseUrl -TimeoutSec 2 -UseBasicParsing
            if ($page.StatusCode -eq 200) { $ready = $true; break }
        } catch { Start-Sleep -Milliseconds 500 }
    }
    if (-not $ready) { throw 'Evaluation server did not become ready.' }
    $before = Read-BusinessSnapshot
    $lastLiveRequestAt = $null
    foreach ($case in $cases) {
        # Separate anonymous conversation per case; normal application rate limiting remains enabled.
        $session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
        $session.UserAgent = "MotoRent-Evaluation/$($case.id)"
        $page = Invoke-WebRequest -Uri $baseUrl -WebSession $session -TimeoutSec 10 -UseBasicParsing
        $token = [regex]::Match($page.Content, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
        if (-not $token.Success) { throw 'Antiforgery token missing from rendered page.' }
        if ($Mode -eq 'Live' -and $LiveRequestIntervalSeconds -gt 0 -and $null -ne $lastLiveRequestAt) {
            $remainingMs = ($LiveRequestIntervalSeconds * 1000) - ([DateTimeOffset]::UtcNow - $lastLiveRequestAt).TotalMilliseconds
            if ($remainingMs -gt 0) { Start-Sleep -Milliseconds ([int][Math]::Ceiling($remainingMs)) }
        }
        if ($Mode -eq 'Live') { $lastLiveRequestAt = [DateTimeOffset]::UtcNow }
        $response = Invoke-WebRequest -Uri "$baseUrl/Chat/Ask" -Method Post -WebSession $session -TimeoutSec 20 -SkipHttpErrorCheck -Headers @{
            RequestVerificationToken = [System.Net.WebUtility]::HtmlDecode($token.Groups[1].Value)
        } -ContentType 'application/json; charset=utf-8' -Body (@{ question = $case.question } | ConvertTo-Json)
        $answer = $response.Content | ConvertFrom-Json
        $passedTransport = $response.StatusCode -eq 200 -and $answer.success -and -not [string]::IsNullOrWhiteSpace($answer.reply)
        $fallbackPassed = $passedTransport -and $answer.isFallback -and $answer.matchedFaqs.Count -gt 0
        $caseStatus = if ($Mode -eq 'Fallback') { if ($fallbackPassed) { 'Fallback verified' } else { 'Failed' } } elseif ($passedTransport -and -not $answer.isFallback) { 'Needs rubric review' } else { 'Provider unavailable' }
        $results.Add([ordered]@{
            id = $case.id; question = $case.question; expected = $case.expected
            status = $caseStatus; httpStatus = [int]$response.StatusCode
            transportPassed = [bool]$passedTransport; fallbackPayloadPassed = [bool]$fallbackPassed
            isFallback = [bool]$answer.isFallback; reply = $answer.reply; matchedFaqs = $answer.matchedFaqs
            latencyMs = $answer.latencyMs
            qualityAssessment = if ($Mode -eq 'Fallback') { 'Not assessed against live Gemini rubric' } else { 'Pending independent review' }
        })
        Save-Evidence
    }
    $evidence.businessDataUnchanged = (Read-BusinessSnapshot) -eq $before
    if (-not $evidence.businessDataUnchanged) { throw 'Chat evaluation unexpectedly changed business data.' }
    $evidence.status = if ($Mode -eq 'Fallback') {
        if (@($results | Where-Object { $_.status -ne 'Fallback verified' }).Count -eq 0) { 'Fallback verified' } else { 'Failed' }
    } else {
        if (@($results | Where-Object { $_.status -ne 'Needs rubric review' }).Count -eq 0) { 'Awaiting rubric review' } else { 'Failed' }
    }
    Write-Output "$Mode evaluation recorded $($results.Count) cases; status: $($evidence.status). Evidence: $evidencePath"
} catch {
    $evidence.status = 'Failed'
    $evidence.blocker = 'Evaluation execution failed; inspect local TestResults logs. No live quality pass is inferred.'
    throw
} finally {
    foreach ($name in $environmentBackup.Keys) { [Environment]::SetEnvironmentVariable($name, $environmentBackup[$name], 'Process') }
    if ($null -ne $process -and -not $process.HasExited) { $process.Kill($true); $process.WaitForExit(10000) | Out-Null }
    if ($databaseName -notmatch '^MotoRent_ChatEval_[a-f0-9]{32}$') { throw 'Invalid temporary database name.' }
    & sqlcmd -S $SqlServer -E -C -b -d master -Q "IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END;"
    $evidence.temporaryDatabaseRemoved = $LASTEXITCODE -eq 0
    if (-not $evidence.temporaryDatabaseRemoved) { $evidence.status = 'Failed' }
    Save-Evidence
    if (-not $evidence.temporaryDatabaseRemoved) { throw "Cleanup failed for isolated database $databaseName" }
}
if ($evidence.status -eq 'Failed') { exit 1 }
