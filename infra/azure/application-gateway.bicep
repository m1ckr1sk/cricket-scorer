@description('Project name used for tags.')
param projectName string = 'cricket-scorer'

@description('Short environment name used for tags.')
param environmentName string = 'dev'

@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Application Gateway resource name.')
param applicationGatewayName string

@description('Optional custom DNS hostname exposed by the gateway, for example scores.example.com. Leave empty to accept requests on the public IP without host header matching.')
param customHostname string = ''

@description('Existing backend hostname exposed by Azure Container Apps, without a scheme.')
param backendFqdn string

@description('Existing virtual network name containing the dedicated Application Gateway subnet.')
param virtualNetworkName string

@description('Dedicated Application Gateway subnet name.')
param applicationGatewaySubnetName string = 'application-gateway'

@description('Azure Application Gateway SKU name.')
@allowed([
  'Standard_v2'
  'WAF_v2'
])
param skuName string = 'Standard_v2'

@description('Minimum Application Gateway capacity units for autoscaling. Use 0 to allow full scale-down during inactivity and reduce idle spend.')
@minValue(0)
param autoscaleMinCapacity int = 0

@description('Maximum Application Gateway capacity units for autoscaling. Azure accepts 2 to 125; keep at 2 to minimise cost.')
@minValue(2)
@maxValue(125)
param autoscaleMaxCapacity int = 2

@description('Public IP resource name for the gateway frontend.')
param publicIpAddressName string = '${applicationGatewayName}-pip'

@description('Resource ID of the Log Analytics workspace for diagnostics.')
param logAnalyticsWorkspaceResourceId string

@secure()
@description('Optional base64-encoded PFX certificate for the HTTPS listener. Leave empty to create HTTP only.')
param sslCertificateData string = ''

@secure()
@description('Password for the optional PFX certificate.')
param sslCertificatePassword string = ''

var enableHttps = !empty(sslCertificateData)
var useHostName = !empty(customHostname)
var sslCertificateName = 'frontend-cert'
var frontendIpConfigurationName = 'public-frontend-ip'
var frontendPortHttpName = 'frontend-port-80'
var frontendPortHttpsName = 'frontend-port-443'
var gatewayIpConfigurationName = 'gateway-ip-config'
var httpListenerName = 'http-listener'
var httpsListenerName = 'https-listener'
var backendPoolName = 'container-app-backend'
var backendHttpSettingsName = 'container-app-https-settings'
var healthProbeName = 'container-app-https-probe'
var httpRuleName = enableHttps ? 'http-to-https-redirect-rule' : 'http-backend-rule'
var httpsRuleName = 'https-backend-rule'
var redirectConfigurationName = 'redirect-http-to-https'
var listenerHostNameProperties = useHostName ? { hostName: customHostname } : {}
var httpsListenerOptionalProperties = union(listenerHostNameProperties, useHostName ? { requireServerNameIndication: true } : {})
var tags = {
  application: projectName
  environment: environmentName
  managedBy: 'github-actions'
  workload: 'application-gateway'
}

resource virtualNetwork 'Microsoft.Network/virtualNetworks@2024-05-01' existing = {
  name: virtualNetworkName
}

resource applicationGatewaySubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' existing = {
  name: applicationGatewaySubnetName
  parent: virtualNetwork
}

resource publicIpAddress 'Microsoft.Network/publicIPAddresses@2024-05-01' = {
  name: publicIpAddressName
  location: location
  tags: tags
  sku: {
    name: 'Standard'
  }
  properties: {
    publicIPAllocationMethod: 'Static'
  }
}

resource applicationGateway 'Microsoft.Network/applicationGateways@2024-05-01' = {
  name: applicationGatewayName
  location: location
  tags: tags
  properties: {
    sku: {
      name: skuName
      tier: skuName
    }
    autoscaleConfiguration: {
      minCapacity: autoscaleMinCapacity
      maxCapacity: autoscaleMaxCapacity
    }
    enableHttp2: true
    gatewayIPConfigurations: [
      {
        name: gatewayIpConfigurationName
        properties: {
          subnet: {
            id: applicationGatewaySubnet.id
          }
        }
      }
    ]
    frontendIPConfigurations: [
      {
        name: frontendIpConfigurationName
        properties: {
          publicIPAddress: {
            id: publicIpAddress.id
          }
        }
      }
    ]
    frontendPorts: concat([
      {
        name: frontendPortHttpName
        properties: {
          port: 80
        }
      }
    ], enableHttps ? [
      {
        name: frontendPortHttpsName
        properties: {
          port: 443
        }
      }
    ] : [])
    sslCertificates: enableHttps
      ? [
          {
            name: sslCertificateName
            properties: {
              data: sslCertificateData
              password: sslCertificatePassword
            }
          }
        ]
      : []
    backendAddressPools: [
      {
        name: backendPoolName
        properties: {
          backendAddresses: [
            {
              fqdn: backendFqdn
            }
          ]
        }
      }
    ]
    probes: [
      {
        name: healthProbeName
        properties: {
          protocol: 'Https'
          path: '/'
          interval: 30
          timeout: 30
          unhealthyThreshold: 3
          pickHostNameFromBackendHttpSettings: true
          match: {
            statusCodes: [
              '200-399'
            ]
          }
        }
      }
    ]
    backendHttpSettingsCollection: [
      {
        name: backendHttpSettingsName
        properties: {
          protocol: 'Https'
          port: 443
          requestTimeout: 30
          cookieBasedAffinity: 'Disabled'
          pickHostNameFromBackendAddress: true
          probe: {
            id: resourceId('Microsoft.Network/applicationGateways/probes', applicationGatewayName, healthProbeName)
          }
        }
      }
    ]
    httpListeners: concat([
      {
        name: httpListenerName
        properties: union({
          frontendIPConfiguration: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendIPConfigurations', applicationGatewayName, frontendIpConfigurationName)
          }
          frontendPort: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendPorts', applicationGatewayName, frontendPortHttpName)
          }
          protocol: 'Http'
        }, listenerHostNameProperties)
      }
    ], enableHttps ? [
      {
        name: httpsListenerName
        properties: union({
          frontendIPConfiguration: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendIPConfigurations', applicationGatewayName, frontendIpConfigurationName)
          }
          frontendPort: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendPorts', applicationGatewayName, frontendPortHttpsName)
          }
          protocol: 'Https'
          sslCertificate: {
            id: resourceId('Microsoft.Network/applicationGateways/sslCertificates', applicationGatewayName, sslCertificateName)
          }
        }, httpsListenerOptionalProperties)
      }
    ] : [])
    redirectConfigurations: enableHttps
      ? [
          {
            name: redirectConfigurationName
            properties: {
              redirectType: 'Permanent'
              includePath: true
              includeQueryString: true
              targetListener: {
                id: resourceId('Microsoft.Network/applicationGateways/httpListeners', applicationGatewayName, httpsListenerName)
              }
            }
          }
        ]
      : []
    requestRoutingRules: concat(enableHttps ? [
      {
        name: httpRuleName
        properties: {
          ruleType: 'Basic'
          priority: 100
          httpListener: {
            id: resourceId('Microsoft.Network/applicationGateways/httpListeners', applicationGatewayName, httpListenerName)
          }
          redirectConfiguration: {
            id: resourceId('Microsoft.Network/applicationGateways/redirectConfigurations', applicationGatewayName, redirectConfigurationName)
          }
        }
      }
    ] : [], [
      {
        name: enableHttps ? httpsRuleName : httpRuleName
        properties: {
          ruleType: 'Basic'
          priority: enableHttps ? 110 : 100
          httpListener: {
            id: resourceId('Microsoft.Network/applicationGateways/httpListeners', applicationGatewayName, enableHttps ? httpsListenerName : httpListenerName)
          }
          backendAddressPool: {
            id: resourceId('Microsoft.Network/applicationGateways/backendAddressPools', applicationGatewayName, backendPoolName)
          }
          backendHttpSettings: {
            id: resourceId('Microsoft.Network/applicationGateways/backendHttpSettingsCollection', applicationGatewayName, backendHttpSettingsName)
          }
        }
      }
    ])
  }
}

resource applicationGatewayDiagnosticSettings 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: '${applicationGateway.name}-diagnostics'
  scope: applicationGateway
  properties: {
    workspaceId: logAnalyticsWorkspaceResourceId
    logs: [
      {
        categoryGroup: 'allLogs'
        enabled: true
      }
    ]
    metrics: [
      {
        category: 'AllMetrics'
        enabled: true
      }
    ]
  }
}

output applicationGatewayId string = applicationGateway.id
output applicationGatewayName string = applicationGateway.name
output publicIpAddress string = publicIpAddress.properties.ipAddress
output publicIpAddressResourceId string = publicIpAddress.id
output customHostname string = customHostname
output backendFqdn string = backendFqdn
