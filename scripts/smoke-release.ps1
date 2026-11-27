#requires -Version 7.0
param(
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\publish\MotoRent'),
    [string]$SqlServer = '.\SQLEXPRESS01',
    [int]$Port = 5199,
    [switch]$InitializeSeparately
)

$ErrorActionPreference = 'Stop'
$portProbe = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Loopback, $Port)
try { $portProbe.Start() } finally { $portProbe.Stop() }
$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$resultPath = Join-Path $PSScriptRoot '..\TestResults'
New-Item -ItemType Directory -Path $resultPath -Force | Out-Null
$resultPath = (Resolve-Path -LiteralPath $resultPath).Path
$databaseName = 'MotoRent_Smoke_' + [Guid]::NewGuid().ToString('N')
$baseUrl = "http://127.0.0.1:$Port"
$appProcess = $null
$checks = [System.Collections.Generic.List[object]]::new()
$environmentBackup = @{}
$testEnvironment = @{
    ASPNETCORE_ENVIRONMENT = 'Production'
    ASPNETCORE_URLS = $baseUrl
    ConnectionStrings__DefaultConnection = "Server=$SqlServer;Database=$databaseName;Trusted_Connection=True;TrustServerCertificate=True"
    # Force a local connection failure; this test never calls Gemini or uses a real key.
    Gemini__ApiKey = 'smoke-test-only'
    Gemini__Endpoint = 'http://127.0.0.1:1'
    Database__InitializeOnly = 'false'
    Database__InitializeOnStartup = 'true'
}

function Assert-Check([string]$Name, [bool]$Passed) {
    $checks.Add([pscustomobject]@{ Name = $Name; Passed = $Passed })
    if (-not $Passed) { throw "Smoke check failed: $Name" }
}

function Get-Token([string]$Html) {
    $match = [regex]::Match($Html, 'name="__RequestVerificationToken"[^>]*value="([^"]+)"')
    if (-not $match.Success) { throw 'Antiforgery token missing from rendered form.' }
    return [System.Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
}

function Get-Page([string]$Path, $Session) {
    $response = Invoke-WebRequest -Uri ($baseUrl + $Path) -WebSession $Session -TimeoutSec 15 -UseBasicParsing
    Assert-Check "GET $Path renders" ($response.StatusCode -eq 200 -and $response.Content -match '<html')
    return $response
}

function Sign-In([string]$Email, [string]$Password) {
    $session = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $loginPage = Invoke-WebRequest -Uri "$baseUrl/Account/Login" -WebSession $session -UseBasicParsing
    $response = Invoke-WebRequest -Uri "$baseUrl/Account/Login" -Method Post -WebSession $session -UseBasicParsing -Body @{
        Email = $Email; Password = $Password
        __RequestVerificationToken = (Get-Token $loginPage.Content)
    }
    Assert-Check "Login $Email" ($session.Cookies.GetCookies([uri]$baseUrl).Name -contains 'MotoRent.Auth')
    return $session
}

try {
    foreach ($name in $testEnvironment.Keys) {
        $environmentBackup[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $testEnvironment[$name], 'Process')
    }
    if ($InitializeSeparately) {
        $env:Database__InitializeOnly = 'true'
        $appProcess = Start-Process -FilePath 'dotnet' -ArgumentList 'MotoRent.Web.dll' -WorkingDirectory $publishPath -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $resultPath 'release-smoke-initialize.log') -RedirectStandardError (Join-Path $resultPath 'release-smoke-initialize-error.log')
        Assert-Check 'InitializeOnly exits successfully without running the web server' ($appProcess.WaitForExit(60000) -and $appProcess.ExitCode -eq 0)
        $seedCounts = & sqlcmd -S $SqlServer -E -C -b -d $databaseName -h -1 -W -Q 'SET NOCOUNT ON; SELECT COUNT(*) FROM RentalOrders'
        Assert-Check 'InitializeOnly seeded all 60 demo orders' ($LASTEXITCODE -eq 0 -and ($seedCounts -join '').Trim() -eq '60')
        $env:Database__InitializeOnly = 'false'
        $env:Database__InitializeOnStartup = 'false'
    }
    $appProcess = Start-Process -FilePath 'dotnet' -ArgumentList 'MotoRent.Web.dll' -WorkingDirectory $publishPath -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $resultPath 'release-smoke-server.log') -RedirectStandardError (Join-Path $resultPath 'release-smoke-server-error.log')
    foreach ($name in $environmentBackup.Keys) {
        [Environment]::SetEnvironmentVariable($name, $environmentBackup[$name], 'Process')
    }

    $ready = $false
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        if ($appProcess.HasExited) { throw 'Release server exited before it was ready; see TestResults logs.' }
        try {
            $homePage = Invoke-WebRequest -Uri $baseUrl -TimeoutSec 2 -UseBasicParsing
            if ($homePage.StatusCode -eq 200) { $ready = $true; break }
        } catch { Start-Sleep -Milliseconds 500 }
    }
    Assert-Check $(if ($InitializeSeparately) { 'Release server starts with startup initialization disabled' } else { 'Release server starts with SQL migrations and demo seed' }) $ready
    $anonymous = [Microsoft.PowerShell.Commands.WebRequestSession]::new()
    $null = Get-Page '/' $anonymous
    $null = Get-Page '/Vehicles' $anonymous
    $null = Get-Page '/Vehicles/Details/1' $anonymous

    $customer = Sign-In 'nguyenvana@gmail.com' 'Khach@123'
    $null = Get-Page '/MyOrders' $customer
    $null = Get-Page '/Booking/Create?vehicleId=1' $customer
    $vietnamToday = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7)).Date
    $pickup = $vietnamToday.AddDays(20).AddHours(9).ToString('yyyy-MM-ddTHH:mm')
    $return = $vietnamToday.AddDays(22).AddHours(9).ToString('yyyy-MM-ddTHH:mm')
    $availability = Invoke-RestMethod -Uri "$baseUrl/Booking/CheckAvailability?vehicleId=1&pickupAt=$pickup&returnAt=$return" -WebSession $customer
    Assert-Check 'Availability API calculates two rental days' ($availability.isAvailable -and $availability.rentalDays -eq 2)
    $bookingPage = Get-Page '/Booking/Create?vehicleId=1' $customer
    $bookingResult = Invoke-WebRequest -Uri "$baseUrl/Booking/Create" -Method Post -WebSession $customer -UseBasicParsing -Body @{
        VehicleId = 1; PickupAt = $pickup; ReturnAt = $return
        CustomerNote = 'Release smoke test'
        __RequestVerificationToken = (Get-Token $bookingPage.Content)
    }
    $detailsUrl = $bookingResult.BaseResponse.RequestMessage.RequestUri
    Assert-Check 'Booking POST creates an order and redirects to its details' ($detailsUrl.AbsolutePath -match '^/MyOrders/Details/\d+$')
    $orderId = [int]($detailsUrl.Segments[-1])
    $null = Get-Page $detailsUrl.PathAndQuery $customer
    $null = Invoke-WebRequest -Uri "$baseUrl/MyOrders/SelfCancel" -Method Post -WebSession $customer -UseBasicParsing -Body @{
        id = $orderId; __RequestVerificationToken = (Get-Token $bookingResult.Content)
    }
    $orderStatus = & sqlcmd -S $SqlServer -E -C -b -d $databaseName -h -1 -W -Q "SET NOCOUNT ON; SELECT CAST([Status] AS int) FROM RentalOrders WHERE Id=$orderId"
    if ($LASTEXITCODE -ne 0) { throw 'Unable to verify cancelled order.' }
    Assert-Check 'Customer cancellation persists Cancelled status' (($orderStatus -join '').Trim() -eq '5')

    $chatPage = Get-Page '/' $anonymous
    $chat = Invoke-RestMethod -Uri "$baseUrl/Chat/Ask" -Method Post -WebSession $anonymous -ContentType 'application/json; charset=utf-8' -Headers @{
        RequestVerificationToken = (Get-Token $chatPage.Content)
    } -Body (@{question='Tiền cọc thuê xe bao nhiêu?'} | ConvertTo-Json)
    Assert-Check 'Chatbot falls back with FAQ content when AI is unavailable' ($chat.isFallback -and $chat.matchedFaqs.Count -gt 0)

    $admin = Sign-In 'admin@motorent.vn' 'Admin@123'
    foreach ($path in @('/Admin', '/Admin/Vehicles', '/Admin/Orders', "/Admin/Orders/Details/$orderId", '/Admin/Reports', '/Admin/PolicyFaqs')) {
        $null = Get-Page $path $admin
    }
    Write-Output "Passed $($checks.Count) HTTP smoke checks. Database: $databaseName"
} finally {
    foreach ($name in $environmentBackup.Keys) {
        [Environment]::SetEnvironmentVariable($name, $environmentBackup[$name], 'Process')
    }
    if ($null -ne $appProcess -and -not $appProcess.HasExited) {
        $appProcess.Kill($true)
        $appProcess.WaitForExit(10000) | Out-Null
    }
    # Only the GUID database generated by this invocation can be removed.
    if ($databaseName -notmatch '^MotoRent_Smoke_[a-f0-9]{32}$') { throw 'Invalid temporary database name.' }
    & sqlcmd -S $SqlServer -E -C -b -d master -Q "IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END;"
    $cleanupSucceeded = $LASTEXITCODE -eq 0
    [pscustomobject]@{
        VerifiedAt = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7)).ToString('o')
        Checks = $checks
        TemporaryDatabaseRemoved = $cleanupSucceeded
        InitializeSeparately = [bool]$InitializeSeparately
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $resultPath 'release-smoke.json') -Encoding utf8
    if (-not $cleanupSucceeded) { throw "Cleanup failed for test database $databaseName" }
}
