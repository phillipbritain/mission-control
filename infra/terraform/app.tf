locals {
  signin_secret_name = "microsoft-provider-authentication-secret"
  github_secret_name = "github-token-kv"
}

resource "azapi_resource" "app" {
  type      = "Microsoft.App/containerApps@2025-01-01"
  name      = var.app_name
  parent_id = azurerm_resource_group.app.id
  location  = azurerm_resource_group.app.location

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.reader.id]
  }

  body = {
    properties = {
      managedEnvironmentId = azapi_resource.environment.id
      configuration = {
        activeRevisionsMode = "Single"
        ingress = {
          external      = true
          targetPort    = 8080
          transport     = "Auto"
          allowInsecure = false
          traffic       = [{ latestRevision = true, weight = 100 }]
        }
      }
      template = {
        containers = [{
          name  = "mission-control"
          image = var.image
          resources = {
            cpu    = 0.25
            memory = "0.5Gi"
          }
          env = [
            # The reader identity, for the Azure SDKs' managed identity sign-in.
            { name = "AZURE_CLIENT_ID", value = azurerm_user_assigned_identity.reader.client_id },
            { name = "Azure__SubscriptionId", value = var.subscription_id },
            { name = "GitHub__Token", secretRef = local.github_secret_name },
          ]
        }]
        # Scaled to zero when nobody is looking: a few seconds' cold start (ADR-0001).
        scale = {
          minReplicas = 0
          maxReplicas = 1
        }
      }
    }
  }

  # The app's secrets, all here as Azure takes them as one list. The sign-in's client secret is sent
  # to Azure but kept out of the state, and sent again when it changes. The GitHub token is read from
  # Key Vault, whose newest version the app picks up by itself (docs/deploy.md, "Secrets").
  sensitive_body = {
    properties = {
      configuration = {
        secrets = [
          { name = local.signin_secret_name, value = azuread_application_password.signin.value },
          {
            name        = local.github_secret_name
            keyVaultUrl = "${azurerm_key_vault.app.vault_uri}secrets/github-token"
            identity    = azurerm_user_assigned_identity.reader.id
          },
        ]
      }
    }
  }
  sensitive_body_version = {
    "properties.configuration.secrets" = "${azuread_application_password.signin.key_id} github-token"
  }

  # The reader identity must be able to read the vault before the app refers to it.
  depends_on = [azurerm_role_assignment.vault_reader]

  response_export_values = {
    fqdn = "properties.configuration.ingress.fqdn"
  }

  lifecycle {
    # GitHub Actions updates the one container's image.
    ignore_changes = [body.properties.template.containers[0].image]
  }
}
