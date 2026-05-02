[CmdletBinding()]
param(
    [string]$ContainerName = 'cricket-scorer-mysql',
    [string]$ComposeService = 'db',
    [string]$Database = 'CRICKET_SCORE',
    [string]$User = 'SCORER_ADMIN',
    [string]$Password = 'SCORER_ADMIN'
)

$seedScriptPath = Join-Path $PSScriptRoot 'testinjection.sql'

if (-not (Test-Path $seedScriptPath)) {
    throw "Seed script not found: $seedScriptPath"
}

$repoRoot = Split-Path $PSScriptRoot -Parent
$resolvedContainerName = $ContainerName
$runningContainer = docker ps --filter "name=^/$ContainerName$" --format "{{.Names}}"

if (-not $runningContainer) {
    $composeContainerId = docker compose -f (Join-Path $repoRoot 'compose.yaml') ps -q $ComposeService 2>$null
    if ($composeContainerId) {
        $resolvedContainerName = $composeContainerId.Trim()
        $runningContainer = $resolvedContainerName
    }
}

if (-not $runningContainer) {
    throw "Neither Docker container '$ContainerName' nor compose service '$ComposeService' is running."
}

Get-Content -Raw $seedScriptPath | docker exec -i $resolvedContainerName mysql "--user=$User" "--password=$Password" $Database

if ($LASTEXITCODE -ne 0) {
    throw 'Failed to load UAT seed data.'
}

Write-Host "Loaded UAT seed data into '$Database' on container '$resolvedContainerName'."
