# Container Apps' built-in sign-in (ADR-0001): Entra ID turns away every account but the owner's
# before a request reaches the app, twice over: only the owner is assigned to the app registration,
# and the sign-in admits only the owner's object ID.

resource "azuread_application" "signin" {
  display_name     = "Mission Control"
  sign_in_audience = "AzureADMyOrg"

  web {
    implicit_grant {
      id_token_issuance_enabled = true
    }
  }

  # Microsoft Graph: User.Read, to sign in.
  required_resource_access {
    resource_app_id = "00000003-0000-0000-c000-000000000000"

    resource_access {
      id   = "e1fe6dd8-ba31-4d61-89e7-88639da4683d"
      type = "Scope"
    }
  }

  lifecycle {
    # The redirect URI is set by azuread_application_redirect_uris below, once the app's address is known.
    ignore_changes = [web[0].redirect_uris]
  }
}

resource "azuread_application_redirect_uris" "signin" {
  application_id = azuread_application.signin.id
  type           = "Web"
  redirect_uris  = ["https://${azapi_resource.app.output.fqdn}/.auth/login/aad/callback"]
}

resource "azuread_service_principal" "signin" {
  client_id                    = azuread_application.signin.client_id
  app_role_assignment_required = true
}

resource "azuread_app_role_assignment" "owner" {
  app_role_id         = "00000000-0000-0000-0000-000000000000" # the default access role
  principal_object_id = var.owner_object_id
  resource_object_id  = azuread_service_principal.signin.object_id
}

# Valid for two years from creation; to rotate it, taint it and apply (docs/deploy.md).
resource "azuread_application_password" "signin" {
  application_id = azuread_application.signin.id
  display_name   = "Container Apps sign-in"
}

resource "azapi_resource" "signin" {
  type      = "Microsoft.App/containerApps/authConfigs@2025-01-01"
  name      = "current"
  parent_id = azapi_resource.app.id

  body = {
    properties = {
      platform = { enabled = true }
      globalValidation = {
        unauthenticatedClientAction = "RedirectToLoginPage"
        redirectToProvider          = "azureactivedirectory"
        # The deploy's check that a new revision serves; it shows nothing but "Healthy".
        excludedPaths = ["/health"]
      }
      identityProviders = {
        azureActiveDirectory = {
          enabled = true
          registration = {
            clientId                = azuread_application.signin.client_id
            clientSecretSettingName = local.signin_secret_name
            openIdIssuer            = "https://login.microsoftonline.com/${var.tenant_id}/v2.0"
          }
          validation = {
            defaultAuthorizationPolicy = {
              allowedPrincipals = { identities = [var.owner_object_id] }
            }
          }
        }
      }
    }
  }
}
