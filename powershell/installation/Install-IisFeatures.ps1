#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installs the IIS features needed to host ServiceDesk.
.DESCRIPTION
    Idempotent. Skips features that are already installed.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param()

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Install-IisFeatures.ps1 must run on Windows Server.'
    exit 2
}

Import-Module ServerManager
$features = @(
    'Web-Server',
    'Web-WebServer',
    'Web-Common-Http',
    'Web-Default-Doc',
    'Web-Dir-Browsing',
    'Web-Http-Errors',
    'Web-Static-Content',
    'Web-Http-Logging',
    'Web-Stat-Compression',
    'Web-Filtering',
    'Web-Mgmt-Console',
    'Web-Mgmt-Tools'
)

$missing = @()
foreach ($feature in $features) {
    $state = Get-WindowsFeature -Name $feature
    if (-not $state.Installed) {
        $missing += $feature
    }
}

if ($missing.Count -eq 0) {
    Write-Host 'IIS features are already installed.'
    return
}

if ($PSCmdlet.ShouldProcess(($missing -join ', '), 'Install Windows features')) {
    Install-WindowsFeature -Name $missing | Out-Null
    Write-Host 'IIS features installed. Restart if Windows asks for one, then run this script again to confirm.'
}
