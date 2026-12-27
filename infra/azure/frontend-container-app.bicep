@description('Project name used as the base for Azure resource naming.')
param projectName string = 'cricket-scorer'

@description('Short environment name, for example dev.')
param environmentName string = 'dev'

@description('Azure region for the container app.')
param location string = resourceGroup().location

@description('Resource ID of the shared Container Apps environment.')
param containerAppsEnvironmentId string

@description('Resource group of the shared Container Apps environment.')
param sharedResourceGroup string

@description('Azure Container Registry login server.')
param registryServer string

@description('Resource ID of the app identity, used to pull images.')
param identityId string

@description('Container image to deploy.')
param image string

@description('Resource ID of the Log Analytics workspace for diagnostics.')
param logAnalyticsWorkspaceResourceId string

@description('Optional public hostname for the front end, for example scores.example.com. Requires customCertificateData.')
param customHostname string = ''

@secure()
@description('Base64-encoded PFX certificate for customHostname.')
param customCertificateData string = ''

@secure()
@description('Password for the PFX certificate.')
param customCertificatePassword string = ''

var useCustomDomain = !empty(customHostname) && !empty(customCertificateData)
var customDomains = useCustomDomain
  ? [
      {
        name: customHostname
        bindingType: 'SniEnabled'
        certificateId: customCertificate.?outputs.id
      }
    ]
  : null
var containerAppName = '${projectName}-${environmentName}-frontend'
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'cricket-scorer'
}

// Certificates belong to the shared environment, not to this app's resource group.
module customCertificate 'frontend-certificate.bicep' = if (useCustomDomain) {
  scope: resourceGroup(sharedResourceGroup)
  params: {
    containerAppsEnvironmentName: last(split(containerAppsEnvironmentId, '/'))
    certificateName: '${projectName}-${environmentName}-domain'
    location: location
    tags: tags
    certificateData: customCertificateData
    certificatePassword: customCertificatePassword
  }
}

resource frontendContainerApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: containerAppName
  location: location
  tags: tags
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
        external: true
        allowInsecure: false
        targetPort: 80
        transport: 'http'
        customDomains: customDomains
      }
      registries: [
        {
          server: registryServer
          identity: identityId
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'frontend'
          image: image
          probes: [
            {
              type: 'Liveness'
              httpGet: {
                path: '/'
                port: 80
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
                path: '/'
                port: 80
                scheme: 'HTTP'
              }
              initialDelaySeconds: 5
              periodSeconds: 10
              timeoutSeconds: 5
              failureThreshold: 6
            }
          ]
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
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

resource frontendContainerAppDiagnosticSettings 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: '${frontendContainerApp.name}-diagnostics'
  scope: frontendContainerApp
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

output frontendContainerAppName string = frontendContainerApp.name
output frontendFqdn string = frontendContainerApp.properties.configuration.ingress.fqdn
