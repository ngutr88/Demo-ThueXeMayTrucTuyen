#requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$Apply,
    [string]$PublishDirectory = (Join-Path $PSScriptRoot '..\publish\MotoRent'),
    [string]$DeployDirectory = 'C:\inetpub\wwwroot\MotoRent',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_-]{0,63}$')][string]$SiteName = 'MotoRent',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_-]{0,63}$')][string]$PoolName = 'MotoRentPool',
    [ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,63}$')][string]$DatabaseName = 'MotoRentIisDemo',
    [string]$SqlServer = '.\SQLEXPRESS01',
    [ValidateRange(1024,65535)][int]$Port = 8088,
    [string]$LanAddress = '127.0.0.1',
    [string]$HostingBundleInstaller
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $PublishDirectory).Path.TrimEnd('\')
$destination = [IO.Path]::GetFullPath($DeployDirectory).TrimEnd('\')
$inetpubRoot = [IO.Path]::GetFullPath('C:\inetpub\wwwroot').TrimEnd('\')
if (-not $destination.StartsWith($inetpubRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'DeployDirectory must be a child directory of C:\inetpub\wwwroot.'
}
if (-not (Test-Path -LiteralPath (Join-Path $source 'web.config')) -or -not (Test-Path -LiteralPath (Join-Path $source 'MotoRent.Web.dll'))) {
    throw 'Publish Release first; web.config and MotoRent.Web.dll are required.'
}
$address = $null
if (-not [Net.IPAddress]::TryParse($LanAddress, [ref]$address) -or $address.AddressFamily -ne [Net.Sockets.AddressFamily]::InterNetwork -or $LanAddress -eq '0.0.0.0') {
    throw 'LanAddress must be a specific local IPv4 address (or 127.0.0.1 for local validation).'
}
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$modulePath = 'C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll'
$plan = [ordered]@{
    Mode = $(if ($Apply) { 'Apply' } else { 'Plan' })
    IsAdministrator = $isAdmin
    IisInstalled = (Test-Path -LiteralPath 'C:\Windows\System32\inetsrv\appcmd.exe')
    HostingModuleInstalled = (Test-Path -LiteralPath $modulePath)
    Source = $source; Destination = $destination
    Site = $SiteName; Pool = $PoolName; Url = "http://${LanAddress}:$Port"
    Database = $DatabaseName
    SqlPermissions = 'db_datareader + db_datawriter; database initialization runs once under deployment account'
    Firewall = $(if ($LanAddress -eq '127.0.0.1') { 'No inbound LAN rule' } else { 'TCP selected port; Private/Domain profiles; LocalSubnet only' })
}
$plan | ConvertTo-Json
if (-not $Apply) { return }
if (-not $isAdmin) { throw 'Windows Administrator is required. Open PowerShell as Administrator and run this prepared script with -Apply.' }
$null = Get-Command sqlcmd -ErrorAction Stop
$null = Get-Command dotnet -ErrorAction Stop
if ($LanAddress -ne '127.0.0.1' -and -not (Get-NetIPAddress -AddressFamily IPv4 | Where-Object IPAddress -eq $LanAddress)) {
    throw 'LanAddress is not assigned to this computer.'
}
if (-not (Test-Path -LiteralPath $modulePath)) {
    if ([string]::IsNullOrWhiteSpace($HostingBundleInstaller)) { throw 'Provide -HostingBundleInstaller with the Microsoft .NET 10 Hosting Bundle installer.' }
    $installer = (Resolve-Path -LiteralPath $HostingBundleInstaller).Path
    $signature = Get-AuthenticodeSignature -LiteralPath $installer
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation(?:,|$)') {
        throw 'Hosting Bundle must have a valid Microsoft Authenticode signature.'
    }
}

$features = @('IIS-WebServerRole','IIS-WebServer','IIS-CommonHttpFeatures','IIS-StaticContent','IIS-DefaultDocument','IIS-HttpErrors','IIS-HttpLogging','IIS-RequestMonitor','IIS-RequestFiltering','IIS-ManagementConsole')
$pendingFeatures = @($features | Where-Object { (Get-WindowsOptionalFeature -Online -FeatureName $_).State -ne 'Enabled' })
if ($pendingFeatures.Count -gt 0) {
    $featureResult = Enable-WindowsOptionalFeature -Online -FeatureName $pendingFeatures -All -NoRestart
    if ($featureResult.RestartNeeded) { throw 'IIS installation requires a Windows restart. Restart at a suitable time, then rerun this script.' }
}
if (-not (Test-Path -LiteralPath $modulePath)) {
    $installProcess = Start-Process -FilePath $installer -ArgumentList '/install','/quiet','/norestart','OPT_NO_X86=1' -WindowStyle Hidden -Wait -PassThru
    if ($installProcess.ExitCode -eq 3010) { throw 'Hosting Bundle requires a Windows restart. Restart at a suitable time, then rerun this script.' }
    if ($installProcess.ExitCode -ne 0) { throw "Hosting Bundle failed with exit code $($installProcess.ExitCode)." }
}
Import-Module WebAdministration
$existingSite = Get-Website -Name $SiteName -ErrorAction SilentlyContinue
if ($existingSite -and ([IO.Path]::GetFullPath($existingSite.physicalPath).TrimEnd('\') -ne $destination -or $existingSite.applicationPool -ne $PoolName)) {
    throw 'The named IIS site already points to another path/pool. Choose distinct names.'
}
$binding = "${LanAddress}:${Port}:"
$conflicting = @(Get-Website | Where-Object { $_.Name -ne $SiteName } | ForEach-Object { $_.bindings.Collection } | Where-Object { $_.protocol -eq 'http' -and ($_.bindingInformation -eq $binding -or $_.bindingInformation -eq "*:${Port}:") })
if ($conflicting.Count -gt 0) { throw 'Another IIS site already uses this address/port.' }
if (Test-Path "IIS:\AppPools\$PoolName") {
    if (@(Get-Website | Where-Object { $_.Name -ne $SiteName -and $_.applicationPool -eq $PoolName }).Count -gt 0 -or
        @(Get-WebApplication | Where-Object { $_.applicationPool -eq $PoolName }).Count -gt 0) {
        throw 'Pool is used by another site. Choose a dedicated pool.'
    }
    if ((Get-WebAppPoolState -Name $PoolName).Value -eq 'Started') { Stop-WebAppPool -Name $PoolName }
} else { New-WebAppPool -Name $PoolName | Out-Null }
Set-ItemProperty "IIS:\AppPools\$PoolName" -Name managedRuntimeVersion -Value ''
Set-ItemProperty "IIS:\AppPools\$PoolName" -Name enable32BitAppOnWin64 -Value $false
Set-ItemProperty "IIS:\AppPools\$PoolName" -Name processModel.identityType -Value 'ApplicationPoolIdentity'
Set-ItemProperty "IIS:\AppPools\$PoolName" -Name processModel.loadUserProfile -Value $true

New-Item -ItemType Directory -Path $destination -Force | Out-Null
# Keep deployment secrets, server configuration and uploaded content on subsequent runs.
# Never print or move those files into the repository.
foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
    $relative = $file.FullName.Substring($source.Length + 1)
    $target = Join-Path $destination $relative
    if ((Test-Path -LiteralPath $target) -and
        ($relative -eq 'web.config' -or $relative -like 'appsettings*.json' -or $relative.StartsWith('wwwroot\uploads\', [StringComparison]::OrdinalIgnoreCase))) {
        continue
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
}
$connectionString = "Server=$SqlServer;Database=$DatabaseName;Trusted_Connection=True;TrustServerCertificate=True"
$backupEnvironment = @{}
$bootstrapEnvironment = @{
    ASPNETCORE_ENVIRONMENT = 'Production'
    ConnectionStrings__DefaultConnection = $connectionString
    Database__InitializeOnly = 'true'
    Database__InitializeOnStartup = 'true'
}
try {
    foreach ($name in $bootstrapEnvironment.Keys) {
        $backupEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
        [Environment]::SetEnvironmentVariable($name, $bootstrapEnvironment[$name], 'Process')
    }
    Push-Location $destination
    try {
        & dotnet (Join-Path $destination 'MotoRent.Web.dll')
        if ($LASTEXITCODE -ne 0) { throw 'Database initialization failed.' }
    } finally { Pop-Location }
} finally {
    foreach ($name in $backupEnvironment.Keys) { [Environment]::SetEnvironmentVariable($name, $backupEnvironment[$name], 'Process') }
}

$poolIdentity = "IIS AppPool\$PoolName"
$sql = @"
USE [master];
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name=N'$poolIdentity') CREATE LOGIN [$poolIdentity] FROM WINDOWS;
USE [$DatabaseName];
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name=N'$poolIdentity') CREATE USER [$poolIdentity] FOR LOGIN [$poolIdentity];
IF IS_ROLEMEMBER(N'db_datareader', N'$poolIdentity') <> 1 ALTER ROLE [db_datareader] ADD MEMBER [$poolIdentity];
IF IS_ROLEMEMBER(N'db_datawriter', N'$poolIdentity') <> 1 ALTER ROLE [db_datawriter] ADD MEMBER [$poolIdentity];
"@
& sqlcmd -S $SqlServer -E -C -b -Q $sql
if ($LASTEXITCODE -ne 0) { throw 'Could not grant the dedicated application pool access to its database.' }
& icacls $destination /grant "${poolIdentity}:(OI)(CI)(RX)" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not grant read access to deployment directory.' }
$uploads = Join-Path $destination 'wwwroot\uploads'
New-Item -ItemType Directory -Path $uploads -Force | Out-Null
& icacls $uploads /grant "${poolIdentity}:(OI)(CI)(M)" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not grant upload-directory write access.' }

$webConfigPath = Join-Path $destination 'web.config'
[xml]$webConfig = Get-Content -LiteralPath $webConfigPath -Raw
$aspNetCore = $webConfig.SelectSingleNode('/configuration/location/system.webServer/aspNetCore')
if ($null -eq $aspNetCore) { throw 'Published web.config has no ASP.NET Core module configuration.' }
$envNode = $aspNetCore.SelectSingleNode('environmentVariables')
if ($null -eq $envNode) { $envNode = $webConfig.CreateElement('environmentVariables'); $null = $aspNetCore.AppendChild($envNode) }
foreach ($entry in @{
    ASPNETCORE_ENVIRONMENT = 'Production'
    ConnectionStrings__DefaultConnection = $connectionString
    Database__InitializeOnStartup = 'false'
    Database__InitializeOnly = 'false'
}.GetEnumerator()) {
    $node = $envNode.SelectSingleNode("environmentVariable[@name='$($entry.Key)']")
    if ($null -eq $node) { $node = $webConfig.CreateElement('environmentVariable'); $node.SetAttribute('name', $entry.Key); $null = $envNode.AppendChild($node) }
    $node.SetAttribute('value', $entry.Value)
}
$webConfig.Save($webConfigPath)
if (-not $existingSite) {
    New-Website -Name $SiteName -PhysicalPath $destination -ApplicationPool $PoolName -Port $Port -IPAddress $LanAddress | Out-Null
} elseif (-not (@($existingSite.bindings.Collection | Where-Object { $_.protocol -eq 'http' -and $_.bindingInformation -eq $binding }).Count)) {
    New-WebBinding -Name $SiteName -Protocol http -Port $Port -IPAddress $LanAddress
}
if ($LanAddress -ne '127.0.0.1') {
    $ruleName = "MotoRent-$SiteName-$Port"
    if (-not (Get-NetFirewallRule -Name $ruleName -ErrorAction SilentlyContinue)) {
        New-NetFirewallRule -Name $ruleName -DisplayName $ruleName -Direction Inbound -Protocol TCP -LocalAddress $LanAddress -LocalPort $Port -RemoteAddress LocalSubnet -Profile Private,Domain -Action Allow | Out-Null
    }
}
Start-Service W3SVC
Start-WebAppPool -Name $PoolName
Start-Website -Name $SiteName
$response = Invoke-WebRequest -Uri "http://${LanAddress}:$Port/" -UseBasicParsing -TimeoutSec 60
if ($response.StatusCode -ne 200) { throw 'IIS home-page validation failed.' }
Write-Output "IIS deployment verified locally: http://${LanAddress}:$Port/. Check this URL on a second device for LAN acceptance."
