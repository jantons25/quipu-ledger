// Quipu Ledger en Azure: Container Apps que se apaga sin uso y Azure SQL con la oferta gratuita.
// La API entra a la base con su identidad administrada: no existe contraseña de SQL.
targetScope = 'resourceGroup'

param ubicacion string = resourceGroup().location

@description('Imagen publicada, por ejemplo ghcr.io/usuario/quipu-api:sha')
param imagen string

@secure()
@minLength(32)
@description('Clave con la que se firman las sesiones')
param claveJwt string

@secure()
@minLength(10)
@description('Contraseña de los usuarios de demostración. Será pública.')
param claveDemo string

@description('Dirección de centinela que recibe las transferencias. Vacía: no se avisa a nadie.')
param centinelaUrl string = ''

@secure()
@description('Secreto compartido con centinela para firmar los avisos')
param centinelaSecreto string = ''

var sufijo = uniqueString(resourceGroup().id)
var conAvisos = !empty(centinelaUrl)

resource identidad 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'quipu-api'
  location: ubicacion
}

resource servidor 'Microsoft.Sql/servers@2023-08-01' = {
  name: 'quipu-${sufijo}'
  location: ubicacion
  properties: {
    minimalTlsVersion: '1.2'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      principalType: 'Application'
      login: identidad.name
      sid: identidad.properties.principalId
      tenantId: tenant().tenantId
    }
  }
}

// Container Apps sin red propia sale por direcciones de Azure que cambian; esta regla las admite.
// La entrada sigue exigiendo una identidad de Entra autorizada.
resource desdeAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01' = {
  parent: servidor
  name: 'servicios-de-azure'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

resource base 'Microsoft.Sql/servers/databases@2023-08-01' = {
  parent: servidor
  name: 'quipu'
  location: ubicacion
  sku: { name: 'GP_S_Gen5', tier: 'GeneralPurpose', family: 'Gen5', capacity: 2 }
  properties: {
    useFreeLimit: true
    freeLimitExhaustionBehavior: 'AutoPause' // Al agotar lo gratuito se detiene en vez de cobrar.
    autoPauseDelay: 60
    minCapacity: json('0.5')
    maxSizeBytes: 34359738368
  }
}

resource registros 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'quipu-registros'
  location: ubicacion
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json('0.1') }
  }
}

resource entorno 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'quipu'
  location: ubicacion
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: registros.properties.customerId
        sharedKey: registros.listKeys().primarySharedKey
      }
    }
  }
}

var conexion = 'Server=${servidor.properties.fullyQualifiedDomainName};Database=quipu;Authentication=Active Directory Managed Identity;User Id=${identidad.properties.clientId};Encrypt=True;Connect Timeout=60'
var variables = concat([
  { name: 'ConnectionStrings__Quipu', value: conexion }
  { name: 'Jwt__Clave', secretRef: 'jwt' }
  { name: 'Demo__Clave', secretRef: 'demo' }
  { name: 'Seguridad__PedidosPorMinuto', value: '120' }
  { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' } // La dirección real del visitante, no la del proxy.
], conAvisos ? [
  { name: 'Centinela__Url', value: centinelaUrl }
  { name: 'Centinela__Secreto', secretRef: 'centinela' }
] : [])

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'quipu-api'
  location: ubicacion
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${identidad.id}': {} } }
  dependsOn: [ base, desdeAzure ]
  properties: {
    managedEnvironmentId: entorno.id
    configuration: {
      ingress: { external: true, targetPort: 8080, allowInsecure: false }
      secrets: concat([
        { name: 'jwt', value: claveJwt }
        { name: 'demo', value: claveDemo }
      ], conAvisos ? [ { name: 'centinela', value: centinelaSecreto } ] : [])
    }
    template: {
      initContainers: [
        {
          name: 'migrar'
          image: imagen
          args: [ '--migrar' ]
          env: variables
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
        }
      ]
      containers: [
        {
          name: 'api'
          image: imagen
          env: variables
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          probes: [ { type: 'Liveness', httpGet: { path: '/salud', port: 8080 } } ]
        }
      ]
      // Un solo servidor, y ninguno sin visitas: así la base también se pausa.
      scale: { minReplicas: 0, maxReplicas: 1 }
    }
  }
}

output direccion string = 'https://${api.properties.configuration.ingress.fqdn}'
