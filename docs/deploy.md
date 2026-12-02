# Deploying Mission Control

Mission Control runs as its own Azure Container App, `mission-control` in `mission-control-rg`, scaled to zero, behind Container Apps' built-in sign-in (ADR-0001). [The Terraform root](../infra/terraform/) manages every resource, including the Entra ID app registration for the sign-in and the read-only roles on each project's resource group. `.github/workflows/deploy.yml` deploys each image.

## What Terraform makes

| File | Resources |
| --- | --- |
| `platform.tf` | the resource group, a Log Analytics workspace for the app's own logs (0.05 GB a day cap), the Container Apps environment |
| `app.tf` | the Container App: one replica at most, none when idle |
| `signin.tf` | the Entra ID app registration with only the owner assigned, its client secret, and the Container App's sign-in admitting only the owner's object ID; `/health` alone is open |
| `identities.tf` | the reader identity the app uses, the Key Vault for the GitHub token, and the GitHub Actions identity that deploys |
| `projects.tf` | Reader, Monitoring Reader, Log Analytics Reader and Cost Management Reader for the reader identity on each project's resource group in `projects.json` |
| `digest.tf` | Azure Communication Services Email (Azure-managed domain) and the scheduled Container Apps job (`mission-control-digest`) that runs the same image with `--digest` |

The state is in ScoreMap's state account, under its own key (`production.azurerm.tfbackend`).

## Running Terraform

Install Terraform 1.13.5 and the Azure CLI. The operator needs Owner (or Contributor and User Access Administrator) on the subscription, so as to create the resource group and the role assignments on each project's group; Application Administrator in the tenant, for the app registration; and Storage Blob Data Contributor on ScoreMap's state container, as for ScoreMap.

```sh
cd infra/terraform
az login
az account set --subscription <production-subscription>
az provider register --namespace Microsoft.Communication --wait   # once per subscription, for the digest's ACS Email
export TF_VAR_subscription_id="$(az account show --query id -o tsv)"
export TF_VAR_tenant_id="$(az account show --query tenantId -o tsv)"
export TF_VAR_owner_object_id="$(az ad signed-in-user show --query id -o tsv)"
export TF_VAR_digest_email="<your-email>"
export TF_VAR_image="$(az containerapp show -g mission-control-rg -n mission-control \
  --query 'properties.template.containers[0].image' -o tsv)"
terraform init -reconfigure -lockfile=readonly -backend-config=production.azurerm.tfbackend
terraform plan -input=false -lock-timeout=60s -var-file=production.tfvars -out=mc.tfplan
terraform apply mc.tfplan
```

After applying, set the `AZURE_DIGEST_JOB_NAME` repository variable from `terraform output github_deploy` so `deploy` updates the digest job's image too. To test the digest manually at any time:

```sh
az containerapp job start -g mission-control-rg -n mission-control-digest
```

`owner_object_id` is the only account that can sign in: run it signed in as the owner.

## First deploy

1. Merge the PR that adds the Terraform. Its push to `main` runs `deploy`, which builds and pushes `ghcr.io/phillipbritain/mission-control:<commit>` and skips the Azure steps (they aren't set up yet). Check the package is public, so the Container App can pull it with no credentials: `docker pull ghcr.io/phillipbritain/mission-control:<commit>` signed out of GHCR. If it isn't, open the package's settings on GitHub and make it public.
2. Run Terraform as above, with `TF_VAR_image=ghcr.io/phillipbritain/mission-control:<commit>` in place of the `az containerapp show` line (the app doesn't exist yet).
3. Give the workflow its settings from `terraform output github_deploy`: the `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` as repository secrets, and `AZURE_RESOURCE_GROUP` and `AZURE_CONTAINERAPP_NAME` as repository variables (`gh secret set` / `gh variable set`).
4. Run `deploy` again (`gh workflow run deploy`) and check it passes.

## Checking the sign-in

Open `terraform output url`:

- On a laptop and on a phone, signed in as the owner: Microsoft's sign-in (with MFA) leads to the page.
- In a private window, as any other Microsoft account: Entra refuses it ("not assigned to a role"), and the app never sees the request.
- Signed out, a browser is sent to Microsoft's sign-in, `curl -i <url>/` answers 401, and `<url>/health` answers `Healthy`.

## Secrets

- **The sign-in's client secret** is made by Terraform (`azuread_application_password.signin`) and lasts two years. To rotate it: `terraform apply -replace=azuread_application_password.signin` with the plan as above.
- **The GitHub token** (read-only, for the status page's packages) lives in the Key Vault as `github-token`, which the app reads as `GitHub__Token`; the owner has Key Vault Secrets Officer on it. Create a fine-grained token with read-only access to each project's repository (Pull requests, Dependabot alerts and Metadata) and add it with `az keyvault secret set --vault-name <vault_name from production.tfvars> -n github-token --value <token>` (or in the portal, under Objects → Secrets). The secret must exist before the app refers to it: a revision whose Key Vault secret is missing doesn't start. To rotate it, add a new version the same way: Container Apps picks it up within 30 minutes.

## App settings

Set in `infra/terraform/app.tf`:

| Setting | Value | Purpose |
| --- | --- | --- |
| `AZURE_CLIENT_ID` | the reader identity's client ID | The identity the Azure SDKs sign in as. |
| `Azure__SubscriptionId` | the subscription | Where the projects' resources are. |
| `GitHub__Token` | the Container Apps secret `github-token-kv`, from Key Vault | Reads Dependabot's pull requests and alerts. |

## Cost

Near zero: the app scales to zero, so it is billed only while open, within Container Apps' monthly free grant, and its logs stay well inside Log Analytics' free allowance. The cold start after it has been idle takes a few seconds.
