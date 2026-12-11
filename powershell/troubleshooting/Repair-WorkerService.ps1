#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Starts the ServiceDesk worker when it is stopped, or restarts it when it is running.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$ServiceName = 'ServiceDeskWorker'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Repair-WorkerService.ps1 must run on Windows.'
    exit 2
}

$service = Get-Service -Name $ServiceName -ErrorAction Stop
if ($service.Status -ne 'Running') {
    if ($PSCmdlet.ShouldProcess($ServiceName, 'Start service')) {
        Start-Service -Name $ServiceName
    }
}
elseif ($PSCmdlet.ShouldProcess($ServiceName, 'Restart service')) {
    Restart-Service -Name $ServiceName -Force
}

$service.Refresh()
$current = Get-Service -Name $ServiceName
if ($current.Status -ne 'Running') {
    throw "Service $ServiceName is $($current.Status) after the repair attempt."
}
Write-Host "Service $ServiceName is running."
