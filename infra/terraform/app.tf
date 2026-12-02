locals {
  signin_secret_name = "microsoft-provider-authentication-secret"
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

  # The sign-in's client secret, sent to Azure but kept out of the state; sent again when it changes.
  sensitive_body = {
    properties = {
      configuration = {
        secrets = [{ name = local.signin_secret_name, value = azuread_application_password.signin.value }]
      }
    }
  }
  sensitive_body_version = {
    "properties.configuration.secrets" = azuread_application_password.signin.key_id
  }

  response_export_values = {
    fqdn = "properties.configuration.ingress.fqdn"
  }

  lifecycle {
    # GitHub Actions updates the one container's image.
    ignore_changes = [body.properties.template.containers[0].image]
  }
}
