@description('Azure region for all resources.')
param location string = resourceGroup().location

@description('Application Gateway resource name.')
param applicationGatewayName string

@description('Custom DNS hostname exposed by the gateway, for example whatthe.cricket.uk.')
param customHostname string

@description('Existing backend hostname exposed by Azure Container Apps, without a scheme.')
param backendFqdn string

@description('Azure Application Gateway SKU name.')
@allowed([
  'Standard_v2'
  'WAF_v2'
])
param skuName string = 'Standard_v2'

@description('Application Gateway instance count when autoscaling is not enabled.')
@minValue(1)
param capacity int = 2

@description('Virtual network name created for the gateway.')
param virtualNetworkName string = '${applicationGatewayName}-vnet'

@description('Virtual network address prefix.')
param virtualNetworkAddressPrefix string = '10.60.0.0/16'

@description('Dedicated Application Gateway subnet name.')
param applicationGatewaySubnetName string = 'application-gateway'

@description('Dedicated Application Gateway subnet prefix.')
param applicationGatewaySubnetPrefix string = '10.60.0.0/24'

@description('Public IP resource name for the gateway frontend.')
param publicIpAddressName string = '${applicationGatewayName}-pip'

@secure()
@description('Optional base64-encoded PFX certificate for the HTTPS listener. Leave empty to create HTTP only.')
param sslCertificateData string = ''

@secure()
@description('Password for the optional PFX certificate.')
param sslCertificatePassword string = ''

var enableHttps = !empty(sslCertificateData)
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
var tags = {
  application: 'cricket-scorer'
  managedBy: 'manual-script'
  workload: 'application-gateway'
}

resource virtualNetwork 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: virtualNetworkName
  location: location
  tags: tags
  properties: {
    addressSpace: {
      addressPrefixes: [
        virtualNetworkAddressPrefix
      ]
    }
  }
}

resource applicationGatewaySubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  name: applicationGatewaySubnetName
  parent: virtualNetwork
  properties: {
    addressPrefix: applicationGatewaySubnetPrefix
  }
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
      capacity: capacity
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
        properties: {
          frontendIPConfiguration: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendIPConfigurations', applicationGatewayName, frontendIpConfigurationName)
          }
          frontendPort: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendPorts', applicationGatewayName, frontendPortHttpName)
          }
          protocol: 'Http'
          hostName: customHostname
        }
      }
    ], enableHttps ? [
      {
        name: httpsListenerName
        properties: {
          frontendIPConfiguration: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendIPConfigurations', applicationGatewayName, frontendIpConfigurationName)
          }
          frontendPort: {
            id: resourceId('Microsoft.Network/applicationGateways/frontendPorts', applicationGatewayName, frontendPortHttpsName)
          }
          protocol: 'Https'
          hostName: customHostname
          requireServerNameIndication: true
          sslCertificate: {
            id: resourceId('Microsoft.Network/applicationGateways/sslCertificates', applicationGatewayName, sslCertificateName)
          }
        }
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

output applicationGatewayId string = applicationGateway.id
output applicationGatewayName string = applicationGateway.name
output publicIpAddress string = publicIpAddress.properties.ipAddress
output customHostname string = customHostname
output backendFqdn string = backendFqdn
