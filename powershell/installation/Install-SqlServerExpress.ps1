#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installs SQL Server Express if the SQLEXPRESS service is not already present.
.PARAMETER InstallerPath
    Path to the SQL Server Express setup executable.
.PARAMETER SaPassword
    sa password used only for a new installation. It is written to a temporary setup file and deleted afterward.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)]
    [string]$InstallerPath,
    [Parameter(Mandatory = $true)]
    [securestring]$SaPassword,
    [string]$InstanceName = 'SQLEXPRESS'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Install-SqlServerExpress.ps1 must run on Windows Server.'
    exit 2
}

$service = Get-Service -Name "MSSQL`$$InstanceName" -ErrorAction SilentlyContinue
if ($service) {
    Write-Host "SQL Server instance $InstanceName is already installed ($($service.Status))."
    return
}

if (-not (Test-Path -LiteralPath $InstallerPath)) {
    throw "SQL Server installer was not found at $InstallerPath."
}

$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SaPassword)
$configPath = Join-Path $env:TEMP ("servicedesk-sql-{0}.ini" -f [guid]::NewGuid().ToString('N'))
try {
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ($plain.Length -lt 8) {
        throw 'The sa password must be at least 8 characters.'
    }

    $config = @"
[OPTIONS]
ACTION=Install
FEATURES=SQLENGINE
INSTANCENAME=$InstanceName
TCPENABLED=1
SECURITYMODE=SQL
SAPWD=$plain
SQLSYSADMINACCOUNTS=BUILTIN\Administrators
IACCEPTSQLSERVERLICENSETERMS=1
QUIET=1
SUPPRESSPRIVACYSTATEMENTNOTICE=1
"@
    Set-Content -LiteralPath $configPath -Value $config -Encoding ASCII
    if ($PSCmdlet.ShouldProcess($InstanceName, 'Install SQL Server Express')) {
        $process = Start-Process -FilePath $InstallerPath -ArgumentList "/ConfigurationFile=`"$configPath`"" -Wait -PassThru
        if ($process.ExitCode -ne 0 -and $process.ExitCode -ne 3010) {
            throw "SQL Server setup exited with code $($process.ExitCode). Review C:\Program Files\Microsoft SQL Server\*\Setup Bootstrap\Log."
        }
        Write-Host "SQL Server Express instance $InstanceName installed."
    }
}
finally {
    $plain = $null
    if ($pointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
    if (Test-Path -LiteralPath $configPath) {
        Remove-Item -LiteralPath $configPath -Force
    }
}
