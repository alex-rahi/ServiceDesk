<#
.SYNOPSIS
    Reports IIS, the worker service, and HTTP health without changing the host.
#>
[CmdletBinding()]
param(
    [string]$SiteName = 'ServiceDesk',
    [string]$AppPoolName = 'ServiceDeskPool',
    [string]$ServiceName = 'ServiceDeskWorker',
    [int]$Port = 8080
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Get-ServiceDeskHealth.ps1 must run on Windows.'
    exit 2
}

Import-Module WebAdministration
$pool = Get-WebAppPoolState -Name $AppPoolName -ErrorAction SilentlyContinue
$site = Get-Website -Name $SiteName -ErrorAction SilentlyContinue
$worker = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue

[pscustomobject]@{
    AppPool = if ($pool) { $pool.Value } else { 'Missing' }
    Site = if ($site) { $site.State } else { 'Missing' }
    WorkerService = if ($worker) { $worker.Status.ToString() } else { 'Missing' }
} | Format-List

try {
    $live = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/health/live" -UseBasicParsing -TimeoutSec 10
    Write-Host "Portal liveness: HTTP $([int]$live.StatusCode)"
}
catch {
    Write-Host "Portal liveness failed: $($_.Exception.Message)"
}

try {
    $ready = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/health/ready" -UseBasicParsing -TimeoutSec 15
    Write-Host "Portal readiness: HTTP $([int]$ready.StatusCode)"
}
catch {
    Write-Host "Portal readiness failed: $($_.Exception.Message)"
}
