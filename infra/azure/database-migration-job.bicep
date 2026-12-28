@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for the Container Apps job.')
param location string = resourceGroup().location

@description('Resource ID of the shared Container Apps environment.')
param containerAppsEnvironmentId string

@description('Azure Container Registry login server.')
param registryServer string

@description('Resource ID of the app identity, used to pull images and read secrets.')
param identityId string

@description('Migration container image to deploy.')
param image string

@description('PostgreSQL server fully qualified domain name.')
param postgresServerFqdn string

@description('PostgreSQL login that owns the database.')
param databaseUser string

@description('Application database name.')
param databaseName string

@description('Start of the Key Vault URL for this app\'s secrets. The secret name goes on the end.')
param keyVaultSecretUrlPrefix string

@description('Resource ID of the Log Analytics workspace for diagnostics.')
param logAnalyticsWorkspaceResourceId string

var jobName = '${projectName}-${environmentName}-db-migrate'
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}

resource databaseMigrationJob 'Microsoft.App/jobs@2024-03-01' = {
  name: jobName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: containerAppsEnvironmentId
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
          identity: identityId
        }
      ]
      secrets: [
        {
          name: 'db-password'
          identity: identityId
          keyVaultUrl: '${keyVaultSecretUrlPrefix}db-password'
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
              value: 'jdbc:postgresql://${postgresServerFqdn}:5432/${databaseName}?sslmode=require'
            }
            {
              name: 'FLYWAY_USER'
              value: databaseUser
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
              value: databaseName
            }
            {
              name: 'PGUSER'
              value: databaseUser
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
