@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Azure Key Vault name resolved before deployment.')
param keyVaultName string

@description('PostgreSQL administrator login name.')
param postgresAdminLogin string = 'scoreradmin'

@description('Application database name.')
param postgresDatabaseName string = 'cricket_score'

@description('PostgreSQL Flexible Server SKU name.')
param postgresSkuName string = 'Standard_B1ms'

@description('PostgreSQL Flexible Server SKU tier.')
@allowed([
  'Burstable'
  'GeneralPurpose'
  'MemoryOptimized'
])
param postgresSkuTier string = 'Burstable'

@description('Provisioned storage for PostgreSQL in GiB.')
param postgresStorageSizeGb int = 32

@description('Log Analytics retention in days.')
param logAnalyticsRetentionInDays int = 30

@description('Value used to force the password management deployment script to rerun when needed.')
param scriptNonce string = 'initial'

var sanitizedProjectName = toLower(replace(projectName, '-', ''))
var uniqueSuffix = substring(uniqueString(subscription().subscriptionId, resourceGroup().id, projectName, environmentName), 0, 6)
var baseName = toLower('${projectName}-${environmentName}')
var logAnalyticsWorkspaceName = '${baseName}-logs'
var containerAppsEnvironmentName = '${baseName}-env'
var containerRegistryName = take('${sanitizedProjectName}${environmentName}${uniqueSuffix}', 50)
var containerAppPullIdentityName = '${baseName}-acr-pull-mi'
var postgresServerName = take('${baseName}-pg-${uniqueSuffix}', 63)
var acrPullRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
var keyVaultSecretsOfficerRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7')
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}

resource logAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsWorkspaceName
  location: location
  tags: tags
  properties: {
    retentionInDays: logAnalyticsRetentionInDays
    sku: {
      name: 'PerGB2018'
    }
  }
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: containerAppsEnvironmentName
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalyticsWorkspace.properties.customerId
        sharedKey: logAnalyticsWorkspace.listKeys().primarySharedKey
      }
    }
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
        minimumCount: 0
        maximumCount: 0
      }
    ]
  }
}

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: containerRegistryName
  location: location
  tags: tags
  sku: {
    name: 'Basic'
  }
  properties: {
    adminUserEnabled: true
    publicNetworkAccess: 'Enabled'
  }
}

resource containerAppPullIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: containerAppPullIdentityName
  location: location
  tags: tags
}

resource containerAppPullIdentityAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(containerRegistry.id, containerAppPullIdentity.id, acrPullRoleDefinitionId)
  scope: containerRegistry
  properties: {
    principalId: containerAppPullIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: acrPullRoleDefinitionId
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: tenant().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enabledForDeployment: false
    enabledForDiskEncryption: false
    enabledForTemplateDeployment: false
    publicNetworkAccess: 'Enabled'
    softDeleteRetentionInDays: 90
  }
}

resource secretScriptIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${baseName}-kv-script-mi'
  location: location
  tags: tags
}

resource secretScriptKeyVaultAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, secretScriptIdentity.id, keyVaultSecretsOfficerRoleDefinitionId)
  scope: keyVault
  properties: {
    principalId: secretScriptIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: keyVaultSecretsOfficerRoleDefinitionId
  }
}

resource generatedSecretsScript 'Microsoft.Resources/deploymentScripts@2023-08-01' = {
  name: '${baseName}-generated-secrets'
  location: location
  tags: tags
  kind: 'AzureCLI'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${secretScriptIdentity.id}': {}
    }
  }
  dependsOn: [
    secretScriptKeyVaultAccess
  ]
  properties: {
    azCliVersion: '2.59.0'
    cleanupPreference: 'OnSuccess'
    forceUpdateTag: scriptNonce
    retentionInterval: 'PT1H'
    timeout: 'PT30M'
    environmentVariables: [
      {
        name: 'KEYVAULT_NAME'
        value: keyVault.name
      }
    ]
    scriptContent: '''
      #!/bin/bash
      set -euo pipefail

      generate_secret() {
        local secret_name="$1"
        local secret_length="$2"
        local existing_value
        existing_value="$(az keyvault secret show --vault-name "$KEYVAULT_NAME" --name "$secret_name" --query value -o tsv 2>/dev/null || true)"

        if [ -n "$existing_value" ]; then
          printf '%s' "$existing_value"
          return
        fi

        local generated_value
        generated_value="$(python3 - "$secret_length" <<'PY'
import secrets
import string
import sys

alphabet = string.ascii_letters + string.digits + "!@#$%^&*()-_=+[]{}"
length = int(sys.argv[1])

while True:
    value = ''.join(secrets.choice(alphabet) for _ in range(length))
    if (
        any(char.islower() for char in value)
        and any(char.isupper() for char in value)
        and any(char.isdigit() for char in value)
        and any(char in "!@#$%^&*()-_=+[]{}" for char in value)
    ):
        print(value)
        break
PY
)"

        az keyvault secret set --vault-name "$KEYVAULT_NAME" --name "$secret_name" --value "$generated_value" --output none
        printf '%s' "$generated_value"
      }

      postgres_admin_password="$(generate_secret 'postgres-admin-password' '32')"
      jwt_signing_secret="$(generate_secret 'jwt-signing-secret' '64')"

      jq -n -c \
        --arg postgresAdminPassword "$postgres_admin_password" \
        --arg jwtSigningSecret "$jwt_signing_secret" \
        '{postgresAdminPassword: $postgresAdminPassword, jwtSigningSecret: $jwtSigningSecret}' \
        > "$AZ_SCRIPTS_OUTPUT_PATH"
    '''
  }
}

resource postgresServer 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: postgresServerName
  location: location
  tags: tags
  sku: {
    name: postgresSkuName
    tier: postgresSkuTier
  }
  properties: {
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: generatedSecretsScript.properties.outputs.postgresAdminPassword
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    createMode: 'Default'
    highAvailability: {
      mode: 'Disabled'
    }
    network: {
      publicNetworkAccess: 'Enabled'
    }
    storage: {
      autoGrow: 'Enabled'
      storageSizeGB: postgresStorageSizeGb
    }
    version: '16'
  }
}

resource postgresDatabase 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgresServer
  name: postgresDatabaseName
  properties: {
    charset: 'UTF8'
    collation: 'en_US.utf8'
  }
}

resource allowAzureServicesFirewallRule 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = {
  parent: postgresServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

output acrId string = containerRegistry.id
output acrLoginServer string = containerRegistry.properties.loginServer
output acrName string = containerRegistry.name
output containerAppPullIdentityClientId string = containerAppPullIdentity.properties.clientId
output containerAppPullIdentityId string = containerAppPullIdentity.id
output containerAppsEnvironmentId string = containerAppsEnvironment.id
output containerAppsEnvironmentName string = containerAppsEnvironment.name
output keyVaultName string = keyVault.name
output postgresDatabaseName string = postgresDatabase.name
output postgresServerFqdn string = postgresServer.properties.fullyQualifiedDomainName
output postgresServerName string = postgresServer.name
