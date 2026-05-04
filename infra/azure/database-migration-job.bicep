@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for the Container Apps job.')
param location string = resourceGroup().location

@description('Existing Container Apps environment name.')
param containerAppsEnvironmentName string

@description('Azure Container Registry login server.')
param registryServer string

@description('Resource ID of the user-assigned managed identity used for ACR image pulls.')
param registryIdentityResourceId string

@description('Resource ID of the user-assigned managed identity used for Key Vault secret references.')
param keyVaultReferenceIdentityResourceId string

@description('Migration container image to deploy.')
param image string

@description('PostgreSQL server fully qualified domain name.')
param postgresServerFqdn string

@description('PostgreSQL administrator login name.')
param postgresAdminLogin string = 'scoreradmin'

@description('Application database name.')
param postgresDatabaseName string = 'cricket_score'

@description('Versionless Key Vault URL for the PostgreSQL administrator password secret.')
param postgresAdminCredentialKeyVaultUrl string

@description('Resource ID of the Log Analytics workspace for diagnostics.')
param logAnalyticsWorkspaceResourceId string

var jobName = '${projectName}-${environmentName}-db-migrate'
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

resource databaseMigrationJob 'Microsoft.App/jobs@2024-03-01' = {
  name: jobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${registryIdentityResourceId}': {}
      '${keyVaultReferenceIdentityResourceId}': {}
    }
  }
  properties: {
    environmentId: containerAppsEnvironment.id
    workloadProfileName: 'Consumption'
    configuration: {
      triggerType: 'Manual'
      manualTriggerConfig: {
        parallelism: 1
        replicaCompletionCount: 1
      }
      replicaRetryLimit: 0
      replicaTimeout: 1800
      registries: [
        {
          server: registryServer
          identity: registryIdentityResourceId
        }
      ]
      secrets: [
        {
          name: 'db-password'
          identity: keyVaultReferenceIdentityResourceId
          keyVaultUrl: postgresAdminCredentialKeyVaultUrl
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'flyway'
          image: image
          command: [
            '/flyway/migrate.sh'
          ]
          env: [
            {
              name: 'FLYWAY_URL'
              value: 'jdbc:postgresql://${postgresServerFqdn}:5432/${postgresDatabaseName}?sslmode=require'
            }
            {
              name: 'FLYWAY_USER'
              value: postgresAdminLogin
            }
            {
              name: 'FLYWAY_PASSWORD'
              secretRef: 'db-password'
            }
            {
              name: 'PGHOST'
              value: postgresServerFqdn
            }
            {
              name: 'PGDATABASE'
              value: postgresDatabaseName
            }
            {
              name: 'PGUSER'
              value: postgresAdminLogin
            }
            {
              name: 'PGPASSWORD'
              secretRef: 'db-password'
            }
            {
              name: 'PGSSLMODE'
              value: 'require'
            }
          ]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
        }
      ]
    }
  }
}

resource databaseMigrationJobDiagnosticSettings 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: '${databaseMigrationJob.name}-diagnostics'
  scope: databaseMigrationJob
  properties: {
    workspaceId: logAnalyticsWorkspaceResourceId
    metrics: [
      {
        category: 'AllMetrics'
        enabled: true
      }
    ]
  }
}

output databaseMigrationJobName string = databaseMigrationJob.name
