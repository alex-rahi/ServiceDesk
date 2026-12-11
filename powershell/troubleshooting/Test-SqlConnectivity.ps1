<#
.SYNOPSIS
    Opens a SQL connection and reports the error number without printing the connection string.
.PARAMETER ConnectionString
    Full ADO.NET connection string. Prefer SQL authentication over the private address, with Encrypt=True.
.PARAMETER ConnectTimeoutSeconds
    Overrides Connect Timeout for the attempt.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [securestring]$ConnectionString,
    [int]$ConnectTimeoutSeconds = 15
)

$ErrorActionPreference = 'Stop'
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($ConnectionString)
$connection = $null
try {
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    if ($plain -notmatch 'Connect Timeout=') {
        $plain = "$plain;Connect Timeout=$ConnectTimeoutSeconds"
    }
    Add-Type -AssemblyName System.Data
    $connection = New-Object System.Data.SqlClient.SqlConnection $plain
    $connection.Open()
    $command = $connection.CreateCommand()
    $command.CommandText = 'SELECT 1'
    $command.CommandTimeout = 5
    $result = $command.ExecuteScalar()
    Write-Host "SQL connectivity succeeded. SELECT 1 returned $result."
    exit 0
}
catch [System.Data.SqlClient.SqlException] {
    $message = $_.Exception.Message -replace 'Password=[^;]*', 'Password=(redacted)'
    Write-Host "SQL error $($_.Exception.Number): $message"
    exit 1
}
catch {
    $message = $_.Exception.Message -replace 'Password=[^;]*', 'Password=(redacted)'
    Write-Host "SQL connectivity failed: $message"
    exit 1
}
finally {
    if ($connection) {
        $connection.Dispose()
    }
    $plain = $null
    if ($pointer -ne [IntPtr]::Zero) {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}
