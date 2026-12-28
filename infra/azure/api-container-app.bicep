@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for the container app.')
param location string = resourceGroup().location

@description('Resource ID of the shared Container Apps environment.')
param containerAppsEnvironmentId string

@description('Azure Container Registry login server.')
param registryServer string

@description('Resource ID of the app identity, used to pull images and read secrets.')
param identityId string

@description('Container image to deploy.')
param image string

@description('PostgreSQL server fully qualified domain name.')
param postgresServerFqdn string

@description('PostgreSQL login for the API. It can read and change rows, but not tables.')
param databaseUser string

@description('Application database name.')
param databaseName string

@description('Start of the Key Vault URL for this app\'s secrets. The secret name goes on the end.')
param keyVaultSecretUrlPrefix string

@description('Resource ID of the Log Analytics workspace for diagnostics.')
param logAnalyticsWorkspaceResourceId string

// Proxies whose forwarded client address the API believes.
var containerAppsNetworks = [
  '10.40.0.0/16' // shared virtual network
  '100.100.0.0/16' // reserved by workload profile environments
  '127.0.0.0/8' // the Container Apps proxy next to the API, inside the same replica
]
// From https://www.cloudflare.com/ips-v4 and https://www.cloudflare.com/ips-v6
var cloudflareNetworks = [
  '173.245.48.0/20'
  '103.21.244.0/22'
  '103.22.200.0/22'
  '103.31.4.0/22'
  '141.101.64.0/18'
  '108.162.192.0/18'
  '190.93.240.0/20'
  '188.114.96.0/20'
  '197.234.240.0/22'
  '198.41.128.0/17'
  '162.158.0.0/15'
  '104.16.0.0/13'
  '104.24.0.0/14'
  '172.64.0.0/13'
  '131.0.72.0/22'
  '2400:cb00::/32'
  '2606:4700::/32'
  '2803:f800::/32'
  '2405:b500::/32'
  '2405:8100::/32'
  '2a06:98c0::/29'
  '2c0f:f248::/32'
]
var trustedNetworks = concat(containerAppsNetworks, cloudflareNetworks)

var containerAppName = '${projectName}-${environmentName}-api'
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}

resource apiContainerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: containerAppName
  location: location
  // The shared power schedule stops this app overnight, along with its database.
  tags: union(tags, { powerSchedule: 'office-hours' })
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: false
        allowInsecure: true
        targetPort: 4000
        transport: 'http'
      }
      registries: [
        {
          server: registryServer
          identity: identityId
        }
      ]
      secrets: [
        {
          name: 'db-readwrite-password'
          identity: identityId
          keyVaultUrl: '${keyVaultSecretUrlPrefix}db-readwrite-password'
        }
        {
          name: 'jwt-secret'
          identity: identityId
          keyVaultUrl: '${keyVaultSecretUrlPrefix}jwt-signing-secret'
        }
        {
          name: 'admin-password'
          identity: identityId
          keyVaultUrl: '${keyVaultSecretUrlPrefix}admin-password'
        }
        {
          name: 'scorer-password'
          identity: identityId
          keyVaultUrl: '${keyVaultSecretUrlPrefix}scorer-password'
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: image
          env: [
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
              value: databaseName
            }
            {
              name: 'DbSettings__UserId'
              value: databaseUser
            }
            {
              name: 'DbSettings__Password'
              secretRef: 'db-readwrite-password'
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
              name: 'Accounts__AdminPassword'
              secretRef: 'admin-password'
            }
            {
              name: 'Accounts__ScorerPassword'
              secretRef: 'scorer-password'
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
            {
              name: 'ProxySettings__TrustedNetworks'
              value: join(trustedNetworks, ',')
            }
          ]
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
        minReplicas: 0
        maxReplicas: 1
      }
    }
  }
}

resource apiContainerAppDiagnosticSettings 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: '${apiContainerApp.name}-diagnostics'
  scope: apiContainerApp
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

output apiContainerAppName string = apiContainerApp.name
output apiFqdn string = apiContainerApp.properties.configuration.ingress.fqdn
