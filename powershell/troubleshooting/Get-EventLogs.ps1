<#
.SYNOPSIS
    Reads recent Windows event log entries used while diagnosing ServiceDesk.
#>
[CmdletBinding()]
param(
    [int]$Newest = 30
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Get-EventLogs.ps1 must run on Windows.'
    exit 2
}

$providers = @('IIS AspNetCore Module V2', 'WAS', 'W3SVC', 'Service Control Manager', '.NET Runtime', 'Application Error')
foreach ($logName in @('Application', 'System')) {
    Write-Host "---- $logName ----"
    Get-WinEvent -FilterHashtable @{ LogName = $logName; Level = 2, 3; StartTime = (Get-Date).AddHours(-12) } -ErrorAction SilentlyContinue |
        Where-Object { $providers -contains $_.ProviderName -or $_.Message -match 'ServiceDesk|AspNetCore|IIS' } |
        Select-Object -First $Newest TimeCreated, ProviderName, Id, LevelDisplayName, Message
}
