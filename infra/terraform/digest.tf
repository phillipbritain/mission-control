# Weekly digest: Azure Communication Services Email (Azure-managed domain) and a scheduled
# Container Apps job running the same image with --digest (docs/deploy.md).

resource "azurerm_email_communication_service" "digest" {
  name                = "${var.app_name}-email"
  resource_group_name = azurerm_resource_group.app.name
  data_location       = "United States"
}

resource "azurerm_email_communication_service_domain" "digest" {
  name             = "AzureManagedDomain"
  email_service_id = azurerm_email_communication_service.digest.id
  domain_management = "AzureManaged"
}

resource "azurerm_communication_service" "digest" {
  name                = "${var.app_name}-comms"
  resource_group_name = azurerm_resource_group.app.name
  data_location       = "United States"
}

resource "azurerm_communication_service_email_domain_association" "digest" {
  communication_service_id = azurerm_communication_service.digest.id
  email_service_domain_id  = azurerm_email_communication_service_domain.digest.id
}

# Lets the reader identity send the weekly digest through ACS Email with managed identity.
resource "azurerm_role_assignment" "digest_email" {
  scope                = azurerm_communication_service.digest.id
  role_definition_name = "Communication and Email Service Owner"
  principal_id         = azurerm_user_assigned_identity.reader.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azapi_resource" "digest_job" {
  type      = "Microsoft.App/jobs@2025-01-01"
  name      = "${var.app_name}-digest"
  parent_id = azurerm_resource_group.app.id
  location  = azurerm_resource_group.app.location

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.reader.id]
  }

  body = {
    properties = {
      environmentId = azapi_resource.environment.id
      configuration = {
        triggerType       = "Schedule"
        replicaTimeout    = 300
        replicaRetryLimit = 1
        scheduleTriggerConfig = {
          cronExpression         = var.digest_cron
          parallelism            = 1
          replicaCompletionCount = 1
        }
        secrets = [
          {
            name        = local.github_secret_name
            keyVaultUrl = "${azurerm_key_vault.app.vault_uri}secrets/github-token"
            identity    = azurerm_user_assigned_identity.reader.id
          },
        ]
      }
      template = {
        containers = [{
          name  = "mission-control-digest"
          image = var.image
          args  = ["--digest"]
          resources = {
            cpu    = 0.25
            memory = "0.5Gi"
          }
          env = [
            { name = "AZURE_CLIENT_ID", value = azurerm_user_assigned_identity.reader.client_id },
            { name = "Azure__SubscriptionId", value = var.subscription_id },
            { name = "GitHub__Token", secretRef = local.github_secret_name },
            { name = "Digest__EmailEndpoint", value = "https://${azurerm_communication_service.digest.hostname}" },
            { name = "Digest__SenderAddress", value = "DoNotReply@${azurerm_email_communication_service_domain.digest.mail_from_sender_domain}" },
            { name = "Digest__RecipientAddress", value = var.digest_email },
            { name = "Digest__MissionControlUrl", value = "https://${azapi_resource.app.output.fqdn}" },
          ]
        }]
      }
    }
  }

  depends_on = [
    azurerm_role_assignment.vault_reader,
    azurerm_role_assignment.digest_email,
    azurerm_communication_service_email_domain_association.digest,
  ]

  lifecycle {
    # GitHub Actions updates the job's image alongside the Container App.
    ignore_changes = [body.properties.template.containers[0].image]
  }
}

resource "azurerm_role_assignment" "deploy_digest_job" {
  scope              = azapi_resource.digest_job.id
  role_definition_id = "${local.role_definitions}/358470bc-b998-42bd-ab17-a7e34c199c0f" # Container Apps Contributor
  principal_id       = azurerm_user_assigned_identity.github.principal_id
  principal_type     = "ServicePrincipal"
}
