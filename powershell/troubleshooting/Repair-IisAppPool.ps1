#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Starts or recycles the ServiceDesk IIS app pool and verifies liveness.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$AppPoolName = 'ServiceDeskPool',
    [int]$Port = 8080
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Repair-IisAppPool.ps1 must run on Windows Server.'
    exit 2
}

Import-Module WebAdministration
$state = (Get-WebAppPoolState -Name $AppPoolName).Value
if ($state -ne 'Started') {
    if ($PSCmdlet.ShouldProcess($AppPoolName, 'Start app pool')) {
        Start-WebAppPool -Name $AppPoolName
    }
}
elseif ($PSCmdlet.ShouldProcess($AppPoolName, 'Recycle app pool')) {
    Restart-WebAppPool -Name $AppPoolName
}

Start-Sleep -Seconds 3
$live = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/health/live" -UseBasicParsing -TimeoutSec 20
if ($live.StatusCode -ne 200) {
    throw "App pool was started but liveness returned HTTP $([int]$live.StatusCode)."
}
Write-Host "App pool $AppPoolName is serving HTTP 200 from /health/live."
