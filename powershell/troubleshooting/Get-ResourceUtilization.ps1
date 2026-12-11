<#
.SYNOPSIS
    Prints CPU, memory, disk, and network utilization for the Windows host.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
if ($env:OS -ne 'Windows_NT') {
    Write-Error 'Get-ResourceUtilization.ps1 must run on Windows.'
    exit 2
}

$os = Get-CimInstance Win32_OperatingSystem
$cpu = Get-CimInstance Win32_Processor | Measure-Object -Property LoadPercentage -Average
$memoryUsed = [math]::Round((($os.TotalVisibleMemorySize - $os.FreePhysicalMemory) / $os.TotalVisibleMemorySize) * 100, 1)
Write-Host ("CPU load: {0} percent" -f [math]::Round($cpu.Average, 1))
Write-Host ("Memory in use: {0} percent of {1} MB" -f $memoryUsed, [math]::Round($os.TotalVisibleMemorySize / 1024, 0))

Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object {
    $free = if ($_.Size -gt 0) { [math]::Round(($_.FreeSpace / $_.Size) * 100, 1) } else { 0 }
    Write-Host ("Disk {0} free: {1} percent ({2} GB free)" -f $_.DeviceID, $free, [math]::Round($_.FreeSpace / 1GB, 1))
}

Get-CimInstance Win32_PerfFormattedData_Tcpip_NetworkInterface | ForEach-Object {
    Write-Host ("Network {0}: sent {1} bytes/sec, received {2} bytes/sec" -f $_.Name, $_.BytesSentPersec, $_.BytesReceivedPersec)
}
