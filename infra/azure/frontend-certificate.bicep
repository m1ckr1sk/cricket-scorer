@description('Shared Container Apps environment name.')
param containerAppsEnvironmentName string

param certificateName string
param location string
param tags object

@secure()
@description('Base64-encoded PFX certificate.')
param certificateData string

@secure()
param certificatePassword string

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' existing = {
  name: containerAppsEnvironmentName
}

resource certificate 'Microsoft.App/managedEnvironments/certificates@2024-03-01' = {
  parent: containerAppsEnvironment
  name: certificateName
  location: location
  tags: tags
  properties: {
    value: certificateData
    password: certificatePassword
  }
}

output id string = certificate.id
