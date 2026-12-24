# Azure deployment

This repository now includes a GitHub Actions deployment workflow for a development Azure environment.

The workflow resolves the Key Vault name at deploy time. If a matching vault already exists in the target resource group, deployment reuses it. If not, the workflow generates a fresh globally unique suffix so deployment does not fail on a soft-deleted or recently purged vault name. The foundation deployment then writes the PostgreSQL admin password and JWT signing secret from GitHub environment secrets into Key Vault as declarative secret resources.

## What gets deployed

The deployment workflow provisions or updates:

- Azure Application Gateway
- Azure Container Registry (ACR)
- Azure Container Apps environment
- database migration Container Apps Job
- API Container App
- frontend Container App
- Azure Database for PostgreSQL Flexible Server
- Azure Key Vault
- Log Analytics workspace
- virtual network, private DNS zones, and workload subnets
- private endpoints for ACR and Key Vault
- user-assigned managed identities for Container App image pulls and Key Vault secret access

The workflow then:

1. provisions the hardened Azure foundation
2. builds the API, frontend, and Flyway images in ACR Tasks
3. deploys the API and frontend to Azure Container Apps
4. runs Flyway migrations from a manual Container Apps Job inside the environment
5. deploys or updates the Application Gateway in front of the frontend Container App
6. verifies the public gateway root and the proxied `/api/health` path

## Files added for deployment

- `.github/workflows/deploy-azure.yml`
- `.github/workflows/azure-scheduled-power.yml`
- `infra/azure/foundation.bicep`
- `infra/azure/application-gateway.bicep`
- `infra/azure/api-container-app.bicep`
- `infra/azure/frontend-container-app.bicep`
- `infra/azure/database-migration-job.bicep`
- `docs/service-unavailable.html`
- `docs/azure-deployment.drawio`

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
| `Microsoft.ManagedIdentity` | User-assigned managed identities for Container App image pulls and workload Key Vault reads |
| `Microsoft.Network` | virtual network, private endpoints, public IPs, and Application Gateway |
| `Microsoft.DBforPostgreSQL` | Azure Database for PostgreSQL Flexible Server, database, and firewall rules |
| `Microsoft.OperationalInsights` | Log Analytics workspace |

From Azure CLI:

```powershell
az account set --subscription <SUBSCRIPTION_ID>

az provider register --namespace Microsoft.App
az provider register --namespace Microsoft.ContainerRegistry
az provider register --namespace Microsoft.KeyVault
az provider register --namespace Microsoft.ManagedIdentity
az provider register --namespace Microsoft.Network
az provider register --namespace Microsoft.DBforPostgreSQL
az provider register --namespace Microsoft.OperationalInsights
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
| `AZURE_APPLICATION_GATEWAY_NAME` | `<project>-<environment>-agw` | Application Gateway resource name override |
| `AZURE_APPLICATION_GATEWAY_HOSTNAME` | empty | Optional listener hostname used by the Application Gateway. Must be a variable: a secret with this name is not read |
| `AZURE_API_CONTAINER_APP_NAME` | `<project>-<environment>-api` | API Container App name override used by scheduled power automation |
| `AZURE_FRONTEND_CONTAINER_APP_NAME` | `<project>-<environment>-frontend` | Frontend Container App name override used by scheduled power automation |
| `AZURE_SERVICE_TIMEZONE` | `Europe/London` | Timezone used by scheduled power automation for local-time decisions |
| `AZURE_FRONTEND_HOSTNAME` | empty | Optional custom domain bound directly to the front-end Container App. Uses the certificate secrets below and needs an `asuid` TXT record in DNS |

## Required GitHub environment secrets

Create these secrets in the `development` GitHub environment before running the deploy or infrastructure what-if workflows:

| Secret | Purpose |
| --- | --- |
| `AZURE_POSTGRES_ADMIN_PASSWORD` | Bootstrap password for the PostgreSQL Flexible Server admin account and the corresponding Key Vault secret |
| `AZURE_JWT_SIGNING_SECRET` | Stable JWT signing key written to Key Vault for the API runtime |

## Optional GitHub environment secrets

Set both secrets below to enable HTTPS termination on the Application Gateway. Leave both unset to deploy an HTTP listener only. The same certificate is installed on the front-end Container App when `AZURE_FRONTEND_HOSTNAME` is set, so it must cover that hostname. To renew it, update both secrets and run the deploy.

The deploy stops if the certificate cannot be read, has expired or does not cover a configured hostname. It warns if a certificate is set without `AZURE_APPLICATION_GATEWAY_HOSTNAME`.

| Secret | Purpose |
| --- | --- |
| `AZURE_APPLICATION_GATEWAY_CERTIFICATE_PFX_BASE64` | Base64-encoded PFX certificate bound to the HTTPS listener |
| `AZURE_APPLICATION_GATEWAY_CERTIFICATE_PASSWORD` | Password for the PFX certificate |

## Workflow triggers

The deployment workflow runs on:

- push to `main`
- manual dispatch from the Actions tab

Manual dispatch can override:

- resource group name
- location
- environment name

## Scheduled power-management workflow

`.github/workflows/azure-scheduled-power.yml` manages dev-environment running hours with Azure OIDC authentication.

- runs at 09:00, 10:00, 11:00, 18:00, 19:00 and 20:00 UTC, which covers the 10:00 start and 19:00 stop in both GMT and BST with one retry after each
- only changes resources that are not already in the right state
- supports manual dispatch with `start`, `stop`, or `auto`
- resolves all target resources from repository variables or naming defaults
- in `auto`, treats 10:00-19:00 (Europe/London) as running hours and 19:00-10:00 as stopped
- stops and starts the API, PostgreSQL and Application Gateway, and keeps the front end available

The front end scales to zero when nobody is visiting. When the page loads, it checks `/api/health`. If the API does not answer, it shows:

- outside 10:00-19:00 (Europe/London): a close of play page
- during running hours: a starting up message, which retries until the API is ready

The hours are set in both the workflow and `front-end/cricket-scores/src/shared/availability/index.ts`. Change them together.

Application Gateway is stopped overnight, so the close of play page is only visible there through the front-end Container App's own address or a domain bound directly to it. The deploy workflow still publishes `docs/service-unavailable.html` to Azure Storage, but nothing uses it now. It can be removed along with Application Gateway.

## Azure architecture

The deployment target is now aligned to the CIS-style hardening work:

- the Application Gateway becomes the public application entry point for the frontend
- the frontend Container App remains publicly reachable as the current Application Gateway backend target
- the API Container App uses **internal ingress** and is reached through the frontend's `/api` reverse-proxy
- PostgreSQL Flexible Server uses private VNet integration with a delegated subnet and private DNS
- ACR and Key Vault use private endpoints plus private DNS zones instead of public data-plane access
- Key Vault has purge protection enabled and denies public network access
- the Container Apps environment is attached to the workload VNet and enables mTLS-encrypted east-west traffic
- foundation reserves a dedicated `application-gateway` subnet inside the shared workload virtual network
- foundation creates one managed identity for ACR image pulls and another for Key Vault secret reads from the workload plane
- the workflow no longer reads secrets from Key Vault or connects directly to PostgreSQL from the GitHub runner
- Azure Monitor diagnostic settings are attached to the main platform resources and application resources

This keeps the frontend reachable for development while removing the public database and secret-access dependencies from the original deployment design.

### Deployment diagram

The editable infrastructure diagram for this deployment lives in [`docs/azure-deployment.drawio`](./azure-deployment.drawio).

Open that file in [diagrams.net](https://app.diagrams.net/) to update the resource layout, labels, or traffic flow as the Azure topology evolves.

## Runtime configuration

### API

The API Container App is configured with:

- `DbSettings__Server`
- `DbSettings__Port=5432`
- `DbSettings__Database`
- `DbSettings__UserId`
- `DbSettings__Password` via Key Vault reference
- `DbSettings__SslMode=Require`
- `JwtSettings__Secret` via Key Vault reference
- `JwtSettings__Issuer=CricketScorer`
- `JwtSettings__Audience=CricketScorerClient`
- `JwtSettings__ExpiryMinutes=480`

Rate limiting defaults (override as needed):

- `RateLimitSettings__AnonymousWritePermitLimit=10`
- `RateLimitSettings__AnonymousWriteWindowSeconds=60`
- `RateLimitSettings__FailedLoginPermitLimit=10`
- `RateLimitSettings__FailedLoginWindowSeconds=900`
- `RateLimitSettings__AuthenticatedReadPermitLimit=120`
- `RateLimitSettings__AuthenticatedReadWindowSeconds=60`
- `RateLimitSettings__AuthenticatedWritePermitLimit=30`
- `RateLimitSettings__AuthenticatedWriteWindowSeconds=60`

`infra/azure/api-container-app.bicep` sets `ProxySettings__TrustedNetworks` to the virtual network, the Container Apps reserved range, Cloudflare's published ranges and the Application Gateway's public IP. The API uses it to find the real client address for the login limit. If Cloudflare changes its ranges, update the list there.

To check it after a deploy, sign in and look for `Sign-in attempt from` in the API logs. The address should be your own public IP (for IPv4, the one shown at `https://www.cloudflare.com/cdn-cgi/trace`), not a proxy's.

The repository now exposes `GET /health` for Container Apps health probes.

### Frontend

The frontend image is built with:

- `REACT_APP_API_BASE_URL=/api`
- `API_PROXY_UPSTREAM=https://<internal-api-container-app-fqdn>`

The public frontend Nginx container proxies `/api/*` to the internal API Container App, so browsers never need direct access to the private API ingress endpoint.

### Application Gateway

The Application Gateway is deployed after the frontend Container App so it can target the live frontend ingress FQDN as its backend pool.

- if `AZURE_APPLICATION_GATEWAY_HOSTNAME` is set, the gateway listener matches that host header
- if the optional certificate secrets are set, the gateway exposes HTTPS and redirects HTTP to HTTPS
- if no certificate is configured, the workflow deploys an HTTP listener and validates it through the gateway public IP

### Database migrations

Flyway runs from a manual Container Apps Job built from `database\flyway\Dockerfile`. The job runs inside the same environment as the workloads, reads the PostgreSQL password from Key Vault through a managed identity, and repairs the specific stale-baseline state that earlier dev deployments could leave behind before invoking `flyway migrate`.

## Running the workflow

1. Add the required GitHub variables.
2. Optionally add the GitHub variables.
3. Open **Actions** in GitHub.
4. Run **Deploy to Azure**, or merge to `main`.

## Notes and limitations

- The workflow currently targets development, even though the resource naming is environment-aware.
- The migration job runs the full Flyway migration chain against the target database. If you need to adopt an existing schema that was created outside Flyway, baseline it explicitly before enabling automated migrations for that environment.
- The frontend Container App serves a static build, so changing the public routing or proxy upstream requires a frontend rebuild.
- The foundation deployment reuses the existing `postgres-admin-password` secret if it already exists, so normal redeploys keep the same database credential.
- The foundation deployment reuses the existing `jwt-signing-secret` secret if it already exists, so normal redeploys keep existing API tokens valid unless you intentionally rotate the secret.
