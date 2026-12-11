#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Installs the ASP.NET Core hosting bundle when the IIS module is missing.
.PARAMETER InstallerPath
    Path to a previously downloaded hosting-bundle executable.
.PARAMETER DownloadUrl
    Optional Microsoft download URL. The script does not embed a password or a license key.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$InstallerPath,
    [string]$DownloadUrl
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Install-DotNetHostingBundle.ps1 must run on Windows Server.'
    exit 2
}

Import-Module WebAdministration
$module = Get-WebGlobalModule -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq 'AspNetCoreModuleV2' }
if ($module) {
    Write-Host 'AspNetCoreModuleV2 is already installed.'
    return
}

if (-not $InstallerPath -and -not $DownloadUrl) {
    throw 'AspNetCoreModuleV2 is missing. Pass -InstallerPath or -DownloadUrl for the .NET 10 Windows hosting bundle.'
}

if (-not $InstallerPath) {
    $InstallerPath = Join-Path $env:TEMP 'dotnet-hosting-bundle.exe'
    if ($PSCmdlet.ShouldProcess($DownloadUrl, 'Download hosting bundle')) {
        Invoke-WebRequest -Uri $DownloadUrl -OutFile $InstallerPath -UseBasicParsing
    }
}

if (-not (Test-Path -LiteralPath $InstallerPath)) {
    throw "Hosting bundle installer was not found at $InstallerPath."
}

if ($PSCmdlet.ShouldProcess($InstallerPath, 'Install ASP.NET Core hosting bundle')) {
    $process = Start-Process -FilePath $InstallerPath -ArgumentList '/install', '/quiet', '/norestart' -Wait -PassThru
    if ($process.ExitCode -ne 0 -and $process.ExitCode -ne 3010) {
        throw "Hosting bundle installer exited with code $($process.ExitCode)."
    }
    Write-Host 'Hosting bundle installed. If the exit code was 3010, reboot before configuring IIS.'
}
