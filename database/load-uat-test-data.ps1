[CmdletBinding()]
param(
    [string]$ContainerName = 'cricket-scorer-postgres',
    [string]$ComposeService = 'db',
    [string]$Database = 'cricket_score',
    [string]$User = 'scoreradmin',
    [string]$Password = 'scoreradmin'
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

Get-Content -Raw $seedScriptPath | docker exec -i -e "PGPASSWORD=$Password" $resolvedContainerName psql "--host=localhost" "--username=$User" "--dbname=$Database" "--set=ON_ERROR_STOP=1"

if ($LASTEXITCODE -ne 0) {
    throw 'Failed to load UAT seed data.'
}

Write-Host "Loaded UAT seed data into '$Database' on container '$resolvedContainerName'."
