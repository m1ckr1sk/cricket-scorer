[CmdletBinding()]
param(
    [string]$ContainerName = 'cricket-scorer-mysql',
    [string]$Database = 'CRICKET_SCORE',
    [string]$User = 'SCORER_ADMIN',
    [string]$Password = 'SCORER_ADMIN'
)

$seedScriptPath = Join-Path $PSScriptRoot 'testinjection.sql'

if (-not (Test-Path $seedScriptPath)) {
    throw "Seed script not found: $seedScriptPath"
}

$runningContainer = docker ps --filter "name=^/$ContainerName$" --format "{{.Names}}"
if (-not $runningContainer) {
    throw "Docker container '$ContainerName' is not running."
}

Get-Content -Raw $seedScriptPath | docker exec -i $ContainerName mysql "--user=$User" "--password=$Password" $Database

if ($LASTEXITCODE -ne 0) {
    throw 'Failed to load UAT seed data.'
}

Write-Host "Loaded UAT seed data into '$Database' on container '$ContainerName'."
