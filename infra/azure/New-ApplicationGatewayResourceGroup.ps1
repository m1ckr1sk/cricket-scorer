[CmdletBinding()]
param(
    [string]$Subscription = 'large',
    [Parameter(Mandatory)]
    [string]$ResourceGroupName,
    [string]$Location = 'uksouth',
    [Parameter(Mandatory)]
    [string]$Hostname,
    [Parameter(Mandatory)]
    [string]$BackendFqdn,
    [string]$ApplicationGatewayName,
    [ValidateSet('Standard_v2', 'WAF_v2')]
    [string]$SkuName = 'Standard_v2',
    [ValidateRange(1, 125)]
    [int]$Capacity = 2,
    [string]$VirtualNetworkAddressPrefix = '10.60.0.0/16',
    [string]$ApplicationGatewaySubnetPrefix = '10.60.0.0/24',
    [string]$PfxPath,
    [SecureString]$PfxPassword
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-PlainTextSecureString {
    param(
        [Parameter(Mandatory)]
        [SecureString]$Value
    )

    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Value)

    try {
        return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}

function Normalize-Hostname {
    param(
        [Parameter(Mandatory)]
        [string]$Value
    )

    $candidate = $Value.Trim()

    if ($candidate -match '^[a-z][a-z0-9+\-.]*://') {
        $candidate = ([Uri]$candidate).Host
    }

    $candidate = $candidate.Trim('/').Trim()

    if ([string]::IsNullOrWhiteSpace($candidate)) {
        throw 'Hostname must not be empty.'
    }

    return $candidate.ToLowerInvariant()
}

function Get-DefaultApplicationGatewayName {
    param(
        [Parameter(Mandatory)]
        [string]$Value
    )

    $segments = $Value.ToLowerInvariant() -split '[^a-z0-9]+'
    $joined = ($segments | Where-Object { $_ }) -join '-'
    $candidate = "$joined-agw"

    if ([string]::IsNullOrWhiteSpace($joined)) {
        throw "Could not derive an Application Gateway name from hostname '$Value'."
    }

    return $candidate.Substring(0, [Math]::Min($candidate.Length, 80)).TrimEnd('-')
}

$templatePath = Join-Path $PSScriptRoot 'application-gateway.bicep'

if (-not (Test-Path $templatePath)) {
    throw "Bicep template not found: $templatePath"
}

$normalizedHostname = Normalize-Hostname -Value $Hostname
$normalizedBackendFqdn = Normalize-Hostname -Value $BackendFqdn

if ([string]::IsNullOrWhiteSpace($ApplicationGatewayName)) {
    $ApplicationGatewayName = Get-DefaultApplicationGatewayName -Value $normalizedHostname
}

$parameters = @{
    location = $Location
    applicationGatewayName = $ApplicationGatewayName
    customHostname = $normalizedHostname
    backendFqdn = $normalizedBackendFqdn
    skuName = $SkuName
    capacity = $Capacity
    virtualNetworkAddressPrefix = $VirtualNetworkAddressPrefix
    applicationGatewaySubnetPrefix = $ApplicationGatewaySubnetPrefix
}

if (-not [string]::IsNullOrWhiteSpace($PfxPath)) {
    if (-not (Test-Path $PfxPath)) {
        throw "PFX file not found: $PfxPath"
    }

    if (-not $PfxPassword) {
        throw 'Provide -PfxPassword when -PfxPath is set.'
    }

    $resolvedPfxPath = (Resolve-Path $PfxPath).Path
    $parameters.sslCertificateData = [Convert]::ToBase64String([IO.File]::ReadAllBytes($resolvedPfxPath))
    $parameters.sslCertificatePassword = Get-PlainTextSecureString -Value $PfxPassword
}

Write-Host "Setting Azure subscription to '$Subscription'..."
az account set --subscription $Subscription | Out-Null

Write-Host "Ensuring resource group '$ResourceGroupName' exists in '$Location'..."
az group create --name $ResourceGroupName --location $Location --output none

$temporaryParametersPath = Join-Path ([IO.Path]::GetTempPath()) ("app-gateway-parameters-{0}.json" -f ([Guid]::NewGuid().ToString('N')))

try {
    $parametersJson = @{
        '$schema' = 'https://schema.management.azure.com/schemas/2019-04-01/deploymentParameters.json#'
        contentVersion = '1.0.0.0'
        parameters = @{}
    }

    foreach ($entry in $parameters.GetEnumerator()) {
        $parametersJson.parameters[$entry.Key] = @{
            value = $entry.Value
        }
    }

    $parametersJson | ConvertTo-Json -Depth 8 | Set-Content -Path $temporaryParametersPath -Encoding utf8

    Write-Host "Deploying Application Gateway '$ApplicationGatewayName'..."
    $deploymentOutputs = az deployment group create `
        --resource-group $ResourceGroupName `
        --name ("application-gateway-{0}" -f (Get-Date -Format 'yyyyMMddHHmmss')) `
        --template-file $templatePath `
        --parameters ("@{0}" -f $temporaryParametersPath) `
        --query properties.outputs `
        --output json

    if ($LASTEXITCODE -ne 0) {
        throw 'Application Gateway deployment failed.'
    }

    $outputs = $deploymentOutputs | ConvertFrom-Json

    Write-Host ''
    Write-Host 'Deployment completed.'
    Write-Host ("Application Gateway: {0}" -f $outputs.applicationGatewayName.value)
    Write-Host ("Public IP: {0}" -f $outputs.publicIpAddress.value)
    Write-Host ("Frontend hostname: {0}" -f $outputs.customHostname.value)
    Write-Host ("Backend hostname: {0}" -f $outputs.backendFqdn.value)
    Write-Host ''
    Write-Host ("Create an A record for {0} pointing to {1}." -f $outputs.customHostname.value, $outputs.publicIpAddress.value)
}
finally {
    if (Test-Path $temporaryParametersPath) {
        Remove-Item $temporaryParametersPath -Force
    }
}
