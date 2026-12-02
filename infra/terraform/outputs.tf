output "url" {
  value = "https://${azapi_resource.app.output.fqdn}"
}

# For the deploy workflow's secrets and variables (docs/deploy.md).
output "github_deploy" {
  value = {
    AZURE_CLIENT_ID         = azurerm_user_assigned_identity.github.client_id
    AZURE_TENANT_ID         = var.tenant_id
    AZURE_SUBSCRIPTION_ID   = var.subscription_id
    AZURE_RESOURCE_GROUP    = azurerm_resource_group.app.name
    AZURE_CONTAINERAPP_NAME = azapi_resource.app.name
    AZURE_DIGEST_JOB_NAME   = azapi_resource.digest_job.name
  }
}

output "digest_sender_address" {
  value = "DoNotReply@${azurerm_email_communication_service_domain.digest.mail_from_sender_domain}"
}
