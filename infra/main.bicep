// Azure target: two container apps (web public, API internal), managed PostgreSQL, secrets in
// Key Vault read with a managed identity. Deploy in two passes: first with deployApps=false to
// create the registry, push the images, then with deployApps=true. See infra/README.md.
targetScope = 'resourceGroup'

@description('Azure region.')
param location string = resourceGroup().location

@allowed(['staging', 'production'])
param environmentName string = 'staging'

param deployApps bool = false
param imageTag string = 'latest'

@secure()
@minLength(16)
param databasePassword string

@secure()
@minLength(32)
param jwtSigningKey string

@description('First administrator, created at startup if absent.')
param adminEmail string

@secure()
@minLength(12)
param adminPassword string

@description('Where alerts are sent.')
param alertEmail string

var suffix = uniqueString(resourceGroup().id, environmentName)
var name = 'gpret-${environmentName}'
var isProduction = environmentName == 'production'
var databaseName = 'gestionpret'
var tags = {
  application: 'gestion-pret'
  environment: environmentName
}
// Built-in role definition ids.
var acrPullRole = '7f951dda-4ed3-4680-a7ca-43fe172d538d'
var secretsUserRole = '4633458b-17de-408a-b874-0445c86b69e6'

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${name}-logs'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: isProduction ? 90 : 30
  }
}

resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${name}-identity'
  location: location
  tags: tags
}

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: 'gpret${suffix}'
  location: location
  tags: tags
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false }
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, identity.id, acrPullRole)
  scope: registry
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRole)
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${name}-db-${suffix}'
  location: location
  tags: tags
  sku: isProduction
    ? { name: 'Standard_D2ds_v5', tier: 'GeneralPurpose' }
    : { name: 'Standard_B1ms', tier: 'Burstable' }
  properties: {
    version: '17'
    administratorLogin: 'gpadmin'
    administratorLoginPassword: databasePassword
    storage: { storageSizeGB: 32, autoGrow: 'Enabled' }
    backup: {
      backupRetentionDays: isProduction ? 35 : 7
      geoRedundantBackup: isProduction ? 'Enabled' : 'Disabled'
    }
    highAvailability: { mode: isProduction ? 'ZoneRedundant' : 'Disabled' }
  }

  resource db 'databases' = {
    name: databaseName
  }

  // Lets Azure-hosted services connect (TLS and password still required). A private network
  // would be the next step for real data.
  resource azureServices 'firewallRules' = {
    name: 'allow-azure-services'
    properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
  }
}

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'gpret-kv-${take(suffix, 12)}'
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    enablePurgeProtection: isProduction ? true : null
  }

  resource connection 'secrets' = {
    name: 'database-connection'
    properties: {
      value: 'Host=${database.properties.fullyQualifiedDomainName};Database=${databaseName};Username=gpadmin;Password=${databasePassword};Ssl Mode=VerifyFull'
    }
  }
  resource jwt 'secrets' = {
    name: 'jwt-signing-key'
    properties: { value: jwtSigningKey }
  }
  resource admin 'secrets' = {
    name: 'admin-password'
    properties: { value: adminPassword }
  }
}

resource secretsAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, identity.id, secretsUserRole)
  scope: vault
  properties: {
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', secretsUserRole)
  }
}

resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${name}-env'
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
  }
}

var identityBlock = {
  type: 'UserAssigned'
  userAssignedIdentities: { '${identity.id}': {} }
}
var registries = [{ server: registry.properties.loginServer, identity: identity.id }]

resource api 'Microsoft.App/containerApps@2024-03-01' = if (deployApps) {
  name: '${name}-api'
  location: location
  tags: tags
  identity: identityBlock
  dependsOn: [acrPull, secretsAccess]
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      // Internal only: the web container is the single public entry point.
      ingress: { external: false, targetPort: 8080, allowInsecure: true }
      registries: registries
      secrets: [
        { name: 'database-connection', keyVaultUrl: vault::connection.properties.secretUri, identity: identity.id }
        { name: 'jwt-signing-key', keyVaultUrl: vault::jwt.properties.secretUri, identity: identity.id }
        { name: 'admin-password', keyVaultUrl: vault::admin.properties.secretUri, identity: identity.id }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: '${registry.properties.loginServer}/api:${imageTag}'
          resources: { cpu: json('0.5'), memory: '1Gi' }
          env: [
            { name: 'ConnectionStrings__Database', secretRef: 'database-connection' }
            { name: 'Jwt__SigningKey', secretRef: 'jwt-signing-key' }
            { name: 'Bootstrap__AdminEmail', value: adminEmail }
            { name: 'Bootstrap__AdminPassword', secretRef: 'admin-password' }
            { name: 'Database__MigrateOnStartup', value: 'true' }
            { name: 'Proxy__Trusted', value: 'true' }
            { name: 'Proxy__Hops', value: '2' }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/health/live', port: 8080 }, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health/ready', port: 8080 }, periodSeconds: 10 }
            { type: 'Startup', httpGet: { path: '/health/live', port: 8080 }, periodSeconds: 5, failureThreshold: 30 }
          ]
        }
      ]
      // One replica at most while migrations run at startup.
      scale: { minReplicas: 1, maxReplicas: 1 }
    }
  }
}

resource web 'Microsoft.App/containerApps@2024-03-01' = if (deployApps) {
  name: '${name}-web'
  location: location
  tags: tags
  identity: identityBlock
  dependsOn: [acrPull]
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      ingress: { external: true, targetPort: 8080, allowInsecure: false }
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'web'
          image: '${registry.properties.loginServer}/web:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [{ name: 'API_UPSTREAM', value: 'http://${api.name}' }]
          probes: [{ type: 'Liveness', httpGet: { path: '/', port: 8080 }, periodSeconds: 30 }]
        }
      ]
      scale: { minReplicas: isProduction ? 2 : 1, maxReplicas: 4 }
    }
  }
}

resource alerts 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${name}-alerts'
  location: 'global'
  tags: tags
  properties: {
    groupShortName: 'gpret'
    enabled: true
    emailReceivers: [{ name: 'operations', emailAddress: alertEmail, useCommonAlertSchema: true }]
  }
}

resource databaseStorageAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${name}-db-storage'
  location: 'global'
  tags: tags
  properties: {
    severity: 2
    enabled: true
    scopes: [database.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'storage'
          metricName: 'storage_percent'
          operator: 'GreaterThan'
          threshold: 80
          timeAggregation: 'Average'
        }
      ]
    }
    actions: [{ actionGroupId: alerts.id }]
  }
}

resource apiRestartAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = if (deployApps) {
  name: '${name}-api-restarts'
  location: 'global'
  tags: tags
  properties: {
    severity: 1
    enabled: true
    scopes: [api.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [
        {
          criterionType: 'StaticThresholdCriterion'
          name: 'restarts'
          metricName: 'RestartCount'
          operator: 'GreaterThan'
          threshold: 3
          timeAggregation: 'Maximum'
        }
      ]
    }
    actions: [{ actionGroupId: alerts.id }]
  }
}

output registryName string = registry.name
output webUrl string = deployApps ? 'https://${web!.properties.configuration.ingress.fqdn}' : ''
