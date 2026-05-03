@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('MySQL administrator login name.')
param mysqlAdminLogin string = 'scoreradmin'

@description('Application database name.')
param mysqlDatabaseName string = 'CRICKET_SCORE'

@description('MySQL Flexible Server SKU name.')
param mysqlSkuName string = 'Standard_B1ms'

@description('MySQL Flexible Server SKU tier.')
@allowed([
  'Burstable'
  'GeneralPurpose'
  'MemoryOptimized'
])
param mysqlSkuTier string = 'Burstable'

@description('Provisioned storage for MySQL in GiB.')
param mysqlStorageSizeGb int = 20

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
var keyVaultName = take('${sanitizedProjectName}-${environmentName}-kv-${uniqueSuffix}', 24)
var mysqlServerName = take('${baseName}-mysql-${uniqueSuffix}', 63)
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
    features: {
      disableLocalAuth: false
      enableLogAccessUsingOnlyResourcePermissions: true
    }
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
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
    adminUserEnabled: false
    publicNetworkAccess: 'Enabled'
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

      mysql_admin_password="$(generate_secret 'mysql-admin-password' '32')"
      jwt_signing_secret="$(generate_secret 'jwt-signing-secret' '64')"

      jq -n -c \
        --arg mysqlAdminPassword "$mysql_admin_password" \
        --arg jwtSigningSecret "$jwt_signing_secret" \
        '{mysqlAdminPassword: $mysqlAdminPassword, jwtSigningSecret: $jwtSigningSecret}' \
        > "$AZ_SCRIPTS_OUTPUT_PATH"
    '''
  }
}

resource mysqlServer 'Microsoft.DBforMySQL/flexibleServers@2023-12-30' = {
  name: mysqlServerName
  location: location
  tags: tags
  sku: {
    name: mysqlSkuName
    tier: mysqlSkuTier
  }
  properties: {
    administratorLogin: mysqlAdminLogin
    administratorLoginPassword: generatedSecretsScript.properties.outputs.mysqlAdminPassword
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
      autoIoScaling: 'Enabled'
      logOnDisk: 'Enabled'
      storageSizeGB: mysqlStorageSizeGb
    }
    version: '8.0.21'
  }
}

resource mysqlDatabase 'Microsoft.DBforMySQL/flexibleServers/databases@2023-12-30' = {
  parent: mysqlServer
  name: mysqlDatabaseName
  properties: {
    charset: 'utf8mb4'
    collation: 'utf8mb4_0900_ai_ci'
  }
}

resource allowAzureServicesFirewallRule 'Microsoft.DBforMySQL/flexibleServers/firewallRules@2023-12-30' = {
  parent: mysqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

output acrId string = containerRegistry.id
output acrLoginServer string = containerRegistry.properties.loginServer
output acrName string = containerRegistry.name
output containerAppsEnvironmentId string = containerAppsEnvironment.id
output containerAppsEnvironmentName string = containerAppsEnvironment.name
output keyVaultName string = keyVault.name
output mysqlDatabaseName string = mysqlDatabase.name
output mysqlServerFqdn string = mysqlServer.properties.fullyQualifiedDomainName
output mysqlServerName string = mysqlServer.name
