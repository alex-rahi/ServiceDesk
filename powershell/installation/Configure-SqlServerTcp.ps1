#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Enables TCP 1433 for SQL Server Express and optionally adds a private firewall rule.
.PARAMETER RemoteCidr
    Private CIDR allowed to reach 1433. The script refuses 0.0.0.0/0.
.DESCRIPTION
    Idempotent. Restarts the instance service only when the TCP settings change.
    The AWS security group remains the outer boundary. Do not publish 1433 to the internet.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$InstanceName = 'SQLEXPRESS',
    [string]$RemoteCidr
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Configure-SqlServerTcp.ps1 must run on Windows Server.'
    exit 2
}

if ($RemoteCidr -eq '0.0.0.0/0' -or $RemoteCidr -eq '*') {
    throw 'Refusing to open SQL Server to every address. Pass a private CIDR or omit -RemoteCidr.'
}

$names = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL'
$instanceId = $names.$InstanceName
if (-not $instanceId) {
    throw "SQL instance $InstanceName was not found in the registry."
}

$tcpKey = "HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\$instanceId\MSSQLServer\SuperSocketNetLib\Tcp"
$ipAll = Join-Path $tcpKey 'IPAll'
$enabled = (Get-ItemProperty -Path $tcpKey -Name Enabled).Enabled
$port = (Get-ItemProperty -Path $ipAll -Name TcpPort).TcpPort
$dynamic = (Get-ItemProperty -Path $ipAll -Name TcpDynamicPorts).TcpDynamicPorts
$changed = $false

if ($enabled -ne 1 -or $port -ne '1433' -or $dynamic) {
    if ($PSCmdlet.ShouldProcess($InstanceName, 'Enable TCP port 1433')) {
        Set-ItemProperty -Path $tcpKey -Name Enabled -Value 1
        Set-ItemProperty -Path $ipAll -Name TcpPort -Value '1433'
        Set-ItemProperty -Path $ipAll -Name TcpDynamicPorts -Value ''
        $changed = $true
    }
}

if ($changed) {
    Restart-Service -Name "MSSQL`$$InstanceName" -Force
    Write-Host 'TCP 1433 enabled and the SQL Server service restarted.'
}
else {
    Write-Host 'TCP 1433 is already configured.'
}

if (-not $RemoteCidr) {
    Write-Host 'No firewall rule was added. SQL Server remains reachable from this host.'
    return
}

$ruleName = 'ServiceDesk SQL 1433'
$existing = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
if ($existing) {
    Set-NetFirewallRule -DisplayName $ruleName -RemoteAddress $RemoteCidr -Enabled True
    Write-Host "Firewall rule $ruleName already exists and now allows $RemoteCidr."
    return
}

if ($PSCmdlet.ShouldProcess($RemoteCidr, 'Allow inbound TCP 1433')) {
    New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow -Protocol TCP -LocalPort 1433 -RemoteAddress $RemoteCidr -Profile Any | Out-Null
    Write-Host "Firewall rule $ruleName created for $RemoteCidr."
}
