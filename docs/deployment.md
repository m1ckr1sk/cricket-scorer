# Azure deployment

This repository now includes a GitHub Actions deployment workflow for a development Azure environment.

The workflow resolves the Key Vault name at deploy time. If a matching vault already exists in the target resource group, deployment reuses it. If not, the workflow generates a fresh globally unique suffix so deployment does not fail on a soft-deleted or recently purged vault name.

## What gets deployed

The deployment workflow provisions or updates:

- Azure Container Registry (ACR)
- Azure Container Apps environment
- API Container App
- frontend Container App
- Azure Database for PostgreSQL Flexible Server
- Azure Key Vault
- Log Analytics workspace
- user-assigned managed identity for Container App image pulls

The workflow then:

1. builds the API and frontend container images
2. pushes them to ACR
3. runs Flyway migrations from `database\objects`
4. deploys the API and frontend to Azure Container Apps
5. verifies both public endpoints

The workflow installs Flyway on the GitHub runner with `red-gate/setup-flyway@v3` before running migrations.

## Files added for deployment

- `.github/workflows/deploy-azure.yml`
- `infra/azure/foundation.bicep`
- `infra/azure/api-container-app.bicep`
- `infra/azure/frontend-container-app.bicep`

## Azure authentication

The deployment workflow authenticates to Azure with GitHub OIDC via `azure/login@v2`. It does **not** use `AZURE_CREDENTIALS` or `--sdk-auth`.

Create a Microsoft Entra app registration for GitHub Actions, add a federated identity credential for this repository, and grant the service principal access to the target subscription or resource group.

For this repository's deploy job, the job runs in the `development` GitHub environment, so the most specific federated credential subject is:

```text
repo:m1ckr1sk/cricket-scorer:environment:development
```

You can create the app registration and service principal from Azure CLI:

```powershell
$subscriptionId = '<SUBSCRIPTION_ID>'
$tenantId = '<TENANT_ID>'
$repoSubject = 'repo:m1ckr1sk/cricket-scorer:environment:development'
$appName = 'cricket-scorer-github-oidc'

$app = az ad app create --display-name $appName --query "{ appId: appId, id: id }" -o json | ConvertFrom-Json
az ad sp create --id $app.appId | Out-Null

$federatedCredential = @{
  name = 'github-development-environment'
  issuer = 'https://token.actions.githubusercontent.com'
  subject = $repoSubject
  audiences = @('api://AzureADTokenExchange')
} | ConvertTo-Json -Depth 5

$federatedCredentialPath = Join-Path $env:TEMP 'cricket-scorer-github-oidc.json'
$federatedCredential | Set-Content -Path $federatedCredentialPath -Encoding utf8
az ad app federated-credential create --id $app.id --parameters @$federatedCredentialPath | Out-Null
Remove-Item $federatedCredentialPath

$servicePrincipalId = az ad sp show --id $app.appId --query id -o tsv
az role assignment create --assignee-object-id $servicePrincipalId --assignee-principal-type ServicePrincipal --role Contributor --scope "/subscriptions/$subscriptionId"
```

## Required GitHub variables

Create these repository variables before running the workflow:

| Variable | Purpose |
| --- | --- |
| `AZURE_CLIENT_ID` | Client ID of the Microsoft Entra app registration used by GitHub OIDC |
| `AZURE_TENANT_ID` | Microsoft Entra tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID used by the deployment |

After switching to OIDC, delete the old `AZURE_CREDENTIALS` repository secret so the repo no longer stores deprecated long-lived Azure credentials.

## Azure resource providers to register

Before the first deployment, make sure these Azure resource providers are registered in the target subscription:

| Provider namespace | Why it is needed |
| --- | --- |
| `Microsoft.App` | Azure Container Apps environment and app resources |
| `Microsoft.ContainerRegistry` | Azure Container Registry |
| `Microsoft.KeyVault` | Key Vault and secrets |
| `Microsoft.ManagedIdentity` | User-assigned managed identities for the deployment script and Container App image pulls |
| `Microsoft.DBforPostgreSQL` | Azure Database for PostgreSQL Flexible Server, database, and firewall rules |
| `Microsoft.OperationalInsights` | Log Analytics workspace |
| `Microsoft.Resources` | Deployment Scripts resource |
| `Microsoft.ContainerInstance` | Backing runtime used by Azure deployment scripts |
| `Microsoft.Storage` | Backing storage used by Azure deployment scripts |

From Azure CLI:

```powershell
az account set --subscription <SUBSCRIPTION_ID>

az provider register --namespace Microsoft.App
az provider register --namespace Microsoft.ContainerRegistry
az provider register --namespace Microsoft.KeyVault
az provider register --namespace Microsoft.ManagedIdentity
az provider register --namespace Microsoft.DBforPostgreSQL
az provider register --namespace Microsoft.OperationalInsights
az provider register --namespace Microsoft.Resources
az provider register --namespace Microsoft.ContainerInstance
az provider register --namespace Microsoft.Storage
```

You can verify registration status with:

```powershell
az provider show --namespace Microsoft.App --query registrationState -o tsv
```

Repeat that command for any namespace above if you want to confirm they are all `Registered`.

## Recommended GitHub variables

These are optional because the workflow has defaults, but setting them keeps the deployment explicit:

| Variable | Default | Purpose |
| --- | --- | --- |
| `AZURE_RESOURCE_GROUP` | `rg-cricket-scorer` | Resource group used by the workflow |
| `AZURE_LOCATION` | `uksouth` | Azure region |
| `AZURE_ENVIRONMENT_NAME` | `dev` | Short environment suffix used in resource names |
| `AZURE_POSTGRES_ADMIN_LOGIN` | `scoreradmin` | PostgreSQL admin login name |
| `AZURE_POSTGRES_DATABASE_NAME` | `cricket_score` | Application database name |

## Workflow triggers

The deployment workflow runs on:

- push to `main`
- manual dispatch from the Actions tab

Manual dispatch can override:

- resource group name
- location
- environment name

## Azure architecture

The current deployment target is development-first:

- the API is deployed as a public Container App on port `4000`
- the frontend is deployed as a public Container App on port `80`
- PostgreSQL Flexible Server is created with public access enabled
- an Azure-services firewall rule is added so the Container Apps environment can connect
- the workflow adds a temporary firewall rule for the GitHub runner so it can run Flyway migrations
- the JWT signing secret is generated during foundation deployment, stored in Azure Key Vault, and then read back by the workflow for API deployment
- the PostgreSQL admin password is generated during foundation deployment, stored in Azure Key Vault, and then read back by the workflow for Flyway migrations and API deployment
- foundation creates a shared user-assigned managed identity with `AcrPull` on ACR, and both Container Apps use that identity to pull images
- the workflow enables ACR ARM-audience authentication before deploying the Container Apps
- the Container Apps environment is created as a workload-profiles environment with the built-in `Consumption` profile, and both apps target that profile explicitly
- the Key Vault name is resolved before foundation deployment so fresh environments can avoid conflicts with deleted vault names while existing environments keep reusing the same vault

This keeps the setup simple for the first deployment while leaving room to tighten networking or split environments later.

## Runtime configuration

### API

The API Container App is configured with:

- `DbSettings__Server`
- `DbSettings__Port=5432`
- `DbSettings__Database`
- `DbSettings__UserId`
- `DbSettings__Password`
- `DbSettings__SslMode=Require`
- `JwtSettings__Secret`
- `JwtSettings__Issuer=CricketScorer`
- `JwtSettings__Audience=CricketScorerClient`
- `JwtSettings__ExpiryMinutes=480`
- `Cors__AllowedOrigins__0=https://<frontend-container-app-fqdn>`

Rate limiting defaults (override as needed):

- `RateLimitSettings__AnonymousWritePermitLimit=10`
- `RateLimitSettings__AnonymousWriteWindowSeconds=60`
- `RateLimitSettings__AuthenticatedReadPermitLimit=120`
- `RateLimitSettings__AuthenticatedReadWindowSeconds=60`
- `RateLimitSettings__AuthenticatedWritePermitLimit=30`
- `RateLimitSettings__AuthenticatedWriteWindowSeconds=60`

The repository now exposes `GET /health` for Container Apps health probes.

### Frontend

The frontend image is built with:

- `REACT_APP_API_BASE_URL=https://<api-container-app-fqdn>`

Because the React app compiles the API base URL into the build, the workflow deploys the API first, then builds and deploys the frontend.
After the frontend deploy completes, the workflow reapplies the API Container App configuration with the deployed frontend URL as the CORS allowlist origin.

## Running the workflow

1. Add the required GitHub secrets.
2. Optionally add the GitHub variables.
3. Open **Actions** in GitHub.
4. Run **Deploy to Azure**, or merge to `main`.

## Notes and limitations

- The workflow currently targets development, even though the resource naming is environment-aware.
- The deployment workflow installs Flyway with `red-gate/setup-flyway@v3` and runs migrations from `database\objects`, which currently contains the initial versioned migration `V1_0_0_0__scorer.sql`.
- The Flyway step uses `baselineOnMigrate` with baseline version `1.0.0.0` so an existing non-empty development database can be adopted without replaying the initial migration.
- The frontend Container App serves a static build, so changing the API URL requires a frontend rebuild.
- The foundation deployment reuses the existing `postgres-admin-password` secret if it already exists, so normal redeploys keep the same database credential.
- The foundation deployment reuses the existing `jwt-signing-secret` secret if it already exists, so normal redeploys keep existing API tokens valid unless you intentionally rotate the secret.
