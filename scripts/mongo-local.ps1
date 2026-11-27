<#
.SYNOPSIS
    Runs a local MongoDB server for fAInance without Docker or an installer.

.DESCRIPTION
    On first run, downloads the official MongoDB Community Server zip for Windows from
    fastdl.mongodb.org, keeps only mongod.exe in <repo>\.mongodb\bin and deletes the zip.
    Then starts mongod in the background on 127.0.0.1 with data in <repo>\.mongodb\data.
    The .mongodb folder is git-ignored.

.EXAMPLE
    .\scripts\mongo-local.ps1            # download (first time) and start
    .\scripts\mongo-local.ps1 -Status    # is it running?
    .\scripts\mongo-local.ps1 -Stop      # stop it
    .\scripts\mongo-local.ps1 -Version 8.0.38 -Port 27018
#>
[CmdletBinding(DefaultParameterSetName = 'Start')]
param(
    # A release series ("8.0" = newest 8.0.x) or an exact version ("8.0.38").
    [Parameter(ParameterSetName = 'Start')]
    [string]$Version = '8.0',

    [int]$Port = 27017,

    [Parameter(ParameterSetName = 'Stop')]
    [switch]$Stop,

    [Parameter(ParameterSetName = 'Status')]
    [switch]$Status
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # Invoke-WebRequest is very slow with the progress bar on PS 5.1

$root    = Join-Path (Split-Path $PSScriptRoot -Parent) '.mongodb'
$binDir  = Join-Path $root 'bin'
$dataDir = Join-Path $root 'data'
$logFile = Join-Path $root 'mongod.log'
$pidFile = Join-Path $root 'mongod.pid'
$mongod  = Join-Path $binDir 'mongod.exe'

function Test-Port([int]$p) {
    $client = New-Object System.Net.Sockets.TcpClient
    try { $client.ConnectAsync('127.0.0.1', $p).Wait(500) -and $client.Connected } catch { $false } finally { $client.Dispose() }
}

function Get-RunningMongod {
    if (-not (Test-Path $pidFile)) { return $null }
    $id = Get-Content $pidFile -ErrorAction SilentlyContinue
    if (-not $id) { return $null }
    Get-Process -Id $id -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -eq 'mongod' }
}

function Resolve-DownloadUrl([string]$requested) {
    if ($requested -match '^\d+\.\d+\.\d+$') {
        return "https://fastdl.mongodb.org/windows/mongodb-windows-x86_64-$requested.zip"
    }
    $catalog = Invoke-RestMethod 'https://downloads.mongodb.org/current.json'
    $release = $catalog.versions | Where-Object { $_.version -like "$requested.*" } | Select-Object -First 1
    if (-not $release) { throw "No MongoDB release found for series '$requested'." }
    $download = $release.downloads | Where-Object { $_.target -eq 'windows' -and $_.arch -eq 'x86_64' -and $_.edition -ne 'enterprise' } |
        Where-Object { $_.archive.url -notmatch 'enterprise' } | Select-Object -First 1
    if (-not $download) { throw "No Windows x86_64 community build listed for MongoDB $($release.version)." }
    return $download.archive.url
}

function Install-Mongod {
    $url = Resolve-DownloadUrl $Version
    $zip = Join-Path $root 'mongodb.zip'
    New-Item -ItemType Directory -Force $binDir | Out-Null

    Write-Host "Downloading $url"
    Write-Host "(about 1 GB because it includes debug symbols; only mongod.exe is kept)"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing

    Write-Host 'Extracting mongod.exe...'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $entry = $archive.Entries | Where-Object { $_.FullName -match '/bin/mongod\.exe$' } | Select-Object -First 1
        if (-not $entry) { throw 'mongod.exe was not found in the downloaded archive.' }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $mongod, $true)
    } finally {
        $archive.Dispose()
    }
    Remove-Item $zip -Force
    Write-Host "Installed $(& $mongod --version | Select-Object -First 1)"
}

if ($Status) {
    $proc = Get-RunningMongod
    if ($proc) { Write-Host "mongod is running (PID $($proc.Id)) on port $Port." }
    elseif (Test-Port $Port) { Write-Host "Something else is listening on port $Port (not started by this script)." }
    else { Write-Host 'mongod is not running.' }
    return
}

if ($Stop) {
    $proc = Get-RunningMongod
    if (-not $proc) { Write-Host 'mongod is not running (nothing to stop).'; return }
    Stop-Process -Id $proc.Id -Confirm:$false
    $proc.WaitForExit(10000) | Out-Null
    Remove-Item $pidFile -Force -ErrorAction SilentlyContinue
    Write-Host "Stopped mongod (PID $($proc.Id))."
    return
}

# --- Start ---
$running = Get-RunningMongod
if ($running) { Write-Host "mongod is already running (PID $($running.Id)) on port $Port."; return }
if (Test-Port $Port) { Write-Host "Port $Port is already in use - a MongoDB server may already be running there."; return }

if (-not (Test-Path $mongod)) { Install-Mongod }
New-Item -ItemType Directory -Force $dataDir | Out-Null

$arguments = @('--dbpath', "`"$dataDir`"", '--port', $Port, '--bind_ip', '127.0.0.1', '--logpath', "`"$logFile`"", '--logappend')
$proc = Start-Process -FilePath $mongod -ArgumentList $arguments -WindowStyle Hidden -PassThru
Set-Content -Path $pidFile -Value $proc.Id

for ($i = 0; $i -lt 40 -and -not (Test-Port $Port); $i++) {
    if ($proc.HasExited) { throw "mongod exited with code $($proc.ExitCode). See $logFile" }
    Start-Sleep -Milliseconds 500
}
if (-not (Test-Port $Port)) { throw "mongod did not start listening on port $Port. See $logFile" }

Write-Host "mongod is running (PID $($proc.Id)) at mongodb://localhost:$Port"
Write-Host "Data: $dataDir"
Write-Host "Stop it with: .\scripts\mongo-local.ps1 -Stop"
