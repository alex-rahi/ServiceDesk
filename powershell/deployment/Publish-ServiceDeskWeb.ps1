#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Publishes the ServiceDesk portal and configures the IIS site and app pool.
.PARAMETER ApiBaseUrl
    Base URL of the OpenShift route or other API. No database password is stored on the portal.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,
    [Parameter(Mandatory = $true)]
    [string]$ApiBaseUrl,
    [string]$SiteName = 'ServiceDesk',
    [string]$AppPoolName = 'ServiceDeskPool',
    [int]$Port = 8080,
    [string]$PublishRoot = 'C:\inetpub\servicedesk'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Publish-ServiceDeskWeb.ps1 must run on Windows Server.'
    exit 2
}

$project = Join-Path $RepoRoot 'application\frontend\ServiceDesk.Web.csproj'
if (-not (Test-Path -LiteralPath $project)) {
    throw "Portal project was not found at $project."
}

if ($PSCmdlet.ShouldProcess($PublishRoot, 'Publish ServiceDesk portal')) {
    & dotnet publish $project -c Release -o $PublishRoot
    if ($LASTEXITCODE -ne 0) {
        throw 'dotnet publish failed for the portal.'
    }
}

Import-Module WebAdministration
if (-not (Test-Path "IIS:\AppPools\$AppPoolName")) {
    New-WebAppPool -Name $AppPoolName | Out-Null
}
Set-ItemProperty "IIS:\AppPools\$AppPoolName" -Name managedRuntimeVersion -Value ''
Set-ItemProperty "IIS:\AppPools\$AppPoolName" -Name processModel.identityType -Value 'ApplicationPoolIdentity'
Set-ItemProperty "IIS:\AppPools\$AppPoolName" -Name startMode -Value 'AlwaysRunning'

if (-not (Get-Website -Name $SiteName -ErrorAction SilentlyContinue)) {
    New-Website -Name $SiteName -PhysicalPath $PublishRoot -ApplicationPool $AppPoolName -Port $Port | Out-Null
}
else {
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name physicalPath -Value $PublishRoot
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name applicationPool -Value $AppPoolName
}

$webConfig = Join-Path $PublishRoot 'web.config'
[xml]$xml = Get-Content -LiteralPath $webConfig
$aspNetCore = $xml.configuration.location.'system.webServer'.aspNetCore
if (-not $aspNetCore) {
    $aspNetCore = $xml.configuration.'system.webServer'.aspNetCore
}
if (-not $aspNetCore) {
    throw 'Published web.config does not contain an aspNetCore element.'
}

$envNode = $aspNetCore.environmentVariables
if (-not $envNode) {
    $envNode = $xml.CreateElement('environmentVariables')
    [void]$aspNetCore.AppendChild($envNode)
}
$variable = $envNode.environmentVariable | Where-Object { $_.name -eq 'Api__BaseUrl' } | Select-Object -First 1
if (-not $variable) {
    $variable = $xml.CreateElement('environmentVariable')
    $variable.SetAttribute('name', 'Api__BaseUrl')
    [void]$envNode.AppendChild($variable)
}
$variable.SetAttribute('value', $ApiBaseUrl.TrimEnd('/'))
$aspNetCore.SetAttribute('stdoutLogEnabled', 'true')
$aspNetCore.SetAttribute('hostingModel', 'inprocess')
$logs = Join-Path $PublishRoot 'logs'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$aspNetCore.SetAttribute('stdoutLogFile', '.\logs\stdout')
$xml.Save($webConfig)

$identity = "IIS AppPool\$AppPoolName"
& icacls $PublishRoot /grant "${identity}:(OI)(CI)RX" /Q | Out-Null
& icacls $logs /grant "${identity}:(OI)(CI)M" /Q | Out-Null

Start-WebAppPool -Name $AppPoolName
Start-Website -Name $SiteName
Write-Host "Portal site $SiteName is configured on port $Port."
