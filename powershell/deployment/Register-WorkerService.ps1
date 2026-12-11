#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Publishes the ticket processor and registers it as a Windows Service.
.PARAMETER SqlConnectionString
    Production SQL connection string. It is written to appsettings.Production.json and is not printed.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,
    [Parameter(Mandatory = $true)]
    [securestring]$SqlConnectionString,
    [string]$ServiceName = 'ServiceDeskWorker',
    [string]$DisplayName = 'ServiceDesk Ticket Processor',
    [string]$PublishRoot = 'C:\Program Files\ServiceDesk\Worker'
)

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Register-WorkerService.ps1 must run on Windows Server.'
    exit 2
}

$project = Join-Path $RepoRoot 'application\worker-service\ServiceDesk.Worker.csproj'
if (-not (Test-Path -LiteralPath $project)) {
    throw "Worker project was not found at $project."
}

$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SqlConnectionString)
try {
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ($plain -notmatch 'Server=' -or $plain -match 'Password=\s*;') {
        throw 'SqlConnectionString must include a Server and a non-empty password or integrated security.'
    }

    if ($PSCmdlet.ShouldProcess($PublishRoot, 'Publish and register the worker service')) {
        New-Item -ItemType Directory -Force -Path $PublishRoot | Out-Null
        & dotnet publish $project -c Release -o $PublishRoot
        if ($LASTEXITCODE -ne 0) {
            throw 'dotnet publish failed for the worker.'
        }

        $settingsPath = Join-Path $PublishRoot 'appsettings.Production.json'
        $settings = @{
            Database = @{
                Provider = 'SqlServer'
                UseMigrations = $true
                SeedDemo = $false
            }
            ConnectionStrings = @{
                SqlServer = $plain
            }
            Worker = @{
                IntervalSeconds = 60
            }
        } | ConvertTo-Json -Depth 5
        Set-Content -LiteralPath $settingsPath -Value $settings -Encoding UTF8
        & icacls $settingsPath /inheritance:r /grant:r 'SYSTEM:(R)' 'Administrators:(R)' | Out-Null

        $binary = Join-Path $PublishRoot 'ServiceDesk.Worker.exe'
        $existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
        if (-not $existing) {
            New-Service -Name $ServiceName -BinaryPathName $binary -DisplayName $DisplayName -StartupType Automatic | Out-Null
        }
        & sc.exe failure $ServiceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null
        Set-Service -Name $ServiceName -StartupType Automatic
        Start-Service -Name $ServiceName
        Write-Host "Windows Service $ServiceName is installed."
    }
}
finally {
    $plain = $null
    if ($pointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}
