@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for the container app.')
param location string = resourceGroup().location

@description('Existing Container Apps environment name.')
param containerAppsEnvironmentName string

@description('Azure Container Registry login server.')
param registryServer string

@description('Resource ID of the user-assigned managed identity used for ACR image pulls.')
param registryIdentityResourceId string

@description('Container image to deploy.')
param image string

@description('PostgreSQL server fully qualified domain name.')
param postgresServerFqdn string

@description('PostgreSQL administrator login name.')
param postgresAdminLogin string = 'scoreradmin'

@secure()
@description('PostgreSQL administrator password.')
param postgresAdminPassword string

@secure()
@description('JWT signing secret.')
param jwtSigningSecret string

@description('Application database name.')
param postgresDatabaseName string = 'cricket_score'

@description('Allowed frontend origins for the API CORS policy.')
param corsAllowedOrigins array = []

var containerAppName = '${projectName}-${environmentName}-api'
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}
var corsOriginEnvironmentVariables = [for (origin, index) in corsAllowedOrigins: {
  name: 'Cors__AllowedOrigins__${index}'
  value: origin
}]

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

resource apiContainerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: containerAppName
  location: location
  tags: tags
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${registryIdentityResourceId}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        allowInsecure: false
        targetPort: 4000
        transport: 'http'
      }
      registries: [
        {
          server: registryServer
          identity: registryIdentityResourceId
        }
      ]
      secrets: [
        {
          name: 'db-password'
          value: postgresAdminPassword
        }
        {
          name: 'jwt-secret'
          value: jwtSigningSecret
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: image
          env: concat([
            {
              name: 'ASPNETCORE_URLS'
              value: 'http://0.0.0.0:4000'
            }
            {
              name: 'DbSettings__Server'
              value: postgresServerFqdn
            }
            {
              name: 'DbSettings__Port'
              value: '5432'
            }
            {
              name: 'DbSettings__Database'
              value: postgresDatabaseName
            }
            {
              name: 'DbSettings__UserId'
              value: postgresAdminLogin
            }
            {
              name: 'DbSettings__Password'
              secretRef: 'db-password'
            }
            {
              name: 'DbSettings__SslMode'
              value: 'Require'
            }
            {
              name: 'JwtSettings__Secret'
              secretRef: 'jwt-secret'
            }
            {
              name: 'JwtSettings__Issuer'
              value: 'CricketScorer'
            }
            {
              name: 'JwtSettings__Audience'
              value: 'CricketScorerClient'
            }
            {
              name: 'JwtSettings__ExpiryMinutes'
              value: '480'
            }
          ], corsOriginEnvironmentVariables)
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/health'
                port: 4000
                scheme: 'HTTP'
              }
              initialDelaySeconds: 10
              periodSeconds: 15
              timeoutSeconds: 5
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 4000
                scheme: 'HTTP'
              }
              initialDelaySeconds: 5
              periodSeconds: 10
              timeoutSeconds: 5
              failureThreshold: 6
            }
          ]
          resources: {
            cpu: json('0.5')
            memory: '1.0Gi'
          }
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output apiContainerAppName string = apiContainerApp.name
output apiFqdn string = apiContainerApp.properties.configuration.ingress.fqdn
