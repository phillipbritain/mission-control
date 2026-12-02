locals {
  # Azure returns role scopes with lowercase "resourcegroups". AzureRM compares that segment exactly.
  lowercase_resource_groups = { from = "resourceGroups/", to = "resourcegroups/" }
  role_definitions          = "/subscriptions/${var.subscription_id}/providers/Microsoft.Authorization/roleDefinitions"
}

# The app's identity, reading the sources (ADR-0001): read-only roles on each project (projects.tf)
# and the GitHub token in the vault.
resource "azurerm_user_assigned_identity" "reader" {
  name                = "${var.app_name}-reader"
  resource_group_name = azurerm_resource_group.app.name
  location            = azurerm_resource_group.app.location
}

resource "azurerm_key_vault" "app" {
  name                       = var.vault_name
  resource_group_name        = azurerm_resource_group.app.name
  location                   = azurerm_resource_group.app.location
  tenant_id                  = var.tenant_id
  sku_name                   = "standard"
  rbac_authorization_enabled = true
  purge_protection_enabled   = true
  soft_delete_retention_days = 90
}

resource "azurerm_role_assignment" "vault_reader" {
  scope                = replace(azurerm_key_vault.app.id, local.lowercase_resource_groups.from, local.lowercase_resource_groups.to)
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.reader.principal_id
  principal_type       = "ServicePrincipal"
}

# The owner sets the GitHub token (docs/deploy.md).
resource "azurerm_role_assignment" "vault_owner" {
  scope                = replace(azurerm_key_vault.app.id, local.lowercase_resource_groups.from, local.lowercase_resource_groups.to)
  role_definition_name = "Key Vault Secrets Officer"
  principal_id         = var.owner_object_id
  principal_type       = "User"
}

# GitHub Actions on main deploys each image (.github/workflows/deploy.yml).
resource "azurerm_user_assigned_identity" "github" {
  name                = "${var.app_name}-github"
  resource_group_name = azurerm_resource_group.app.name
  location            = azurerm_resource_group.app.location
}

resource "azurerm_federated_identity_credential" "github" {
  name                      = "github-main"
  user_assigned_identity_id = azurerm_user_assigned_identity.github.id
  issuer                    = "https://token.actions.githubusercontent.com"
  audience                  = ["api://AzureADTokenExchange"]
  subject                   = var.github_subject
}

resource "azurerm_role_assignment" "deploy" {
  scope              = replace(azapi_resource.app.id, local.lowercase_resource_groups.from, local.lowercase_resource_groups.to)
  role_definition_id = "${local.role_definitions}/358470bc-b998-42bd-ab17-a7e34c199c0f" # Container Apps Contributor
  principal_id       = azurerm_user_assigned_identity.github.principal_id
  principal_type     = "ServicePrincipal"
}

resource "azurerm_role_assignment" "join" {
  scope              = replace(azapi_resource.environment.id, local.lowercase_resource_groups.from, local.lowercase_resource_groups.to)
  role_definition_id = "${local.role_definitions}/f3bd1b5c-91fa-40e7-afe7-0c11d331232c" # Container Apps Operator, to join the environment
  principal_id       = azurerm_user_assigned_identity.github.principal_id
  principal_type     = "ServicePrincipal"
}
