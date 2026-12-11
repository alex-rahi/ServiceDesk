#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Stops or restores a local IIS app pool or Windows Service for a lab exercise.
.DESCRIPTION
    This changes local service state. It does not contact AWS. Run the matching recovery action afterward.
.PARAMETER Exercise
    IisAppPoolFailure, IisAppPoolRecovery, WorkerFailure, or WorkerRecovery.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('IisAppPoolFailure', 'IisAppPoolRecovery', 'WorkerFailure', 'WorkerRecovery')]
    [string]$Exercise,
    [string]$AppPoolName = 'ServiceDeskPool',
    [string]$ServiceName = 'ServiceDeskWorker'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Invoke-LabExercise.ps1 must run on Windows Server.'
    exit 2
}

switch ($Exercise) {
    'IisAppPoolFailure' {
        Import-Module WebAdministration
        if ($PSCmdlet.ShouldProcess($AppPoolName, 'Stop app pool')) {
            Stop-WebAppPool -Name $AppPoolName
            $state = (Get-WebAppPoolState -Name $AppPoolName).Value
            if ($state -eq 'Stopped') {
                Write-Host "App pool $AppPoolName is stopped. Run -Exercise IisAppPoolRecovery when you finish the diagnosis."
            }
            else {
                throw "App pool $AppPoolName is $state, not Stopped."
            }
        }
    }
    'IisAppPoolRecovery' {
        & "$PSScriptRoot\Repair-IisAppPool.ps1" -AppPoolName $AppPoolName
    }
    'WorkerFailure' {
        if ($PSCmdlet.ShouldProcess($ServiceName, 'Stop worker service')) {
            Stop-Service -Name $ServiceName -Force
            $status = (Get-Service -Name $ServiceName).Status
            if ($status -ne 'Stopped') {
                throw "Service $ServiceName is $status, not Stopped."
            }
            Write-Host "Service $ServiceName is stopped. Run -Exercise WorkerRecovery when you finish the diagnosis."
        }
    }
    'WorkerRecovery' {
        & "$PSScriptRoot\Repair-WorkerService.ps1" -ServiceName $ServiceName
    }
}
