resource "azurerm_resource_group" "app" {
  name     = var.resource_group_name
  location = var.location
}

# Mission Control's own container logs; tiny, and capped well inside the free allowance.
resource "azapi_resource" "logs" {
  type      = "Microsoft.OperationalInsights/workspaces@2023-09-01"
  name      = "${var.app_name}-logs"
  parent_id = azurerm_resource_group.app.id
  location  = azurerm_resource_group.app.location

  body = {
    properties = {
      sku = {
        name = "PerGB2018"
      }
      retentionInDays = 30
      workspaceCapping = {
        dailyQuotaGb = 0.05
      }
    }
  }

  response_export_values = {
    customer_id = "properties.customerId"
  }
}

# The workspace's key, which Azure needs to create the environment: read at apply time and sent
# write-only, so it never enters the state.
ephemeral "azapi_resource_action" "logs_keys" {
  type        = "Microsoft.OperationalInsights/workspaces@2023-09-01"
  resource_id = azapi_resource.logs.id
  action      = "sharedKeys"
  method      = "POST"

  response_export_values = {
    shared_key = "primarySharedKey"
  }
}

resource "azapi_resource" "environment" {
  type      = "Microsoft.App/managedEnvironments@2025-01-01"
  name      = "${var.app_name}-env"
  parent_id = azurerm_resource_group.app.id
  location  = azurerm_resource_group.app.location

  body = {
    properties = {
      appLogsConfiguration = {
        destination = "log-analytics"
        logAnalyticsConfiguration = {
          customerId = azapi_resource.logs.output.customer_id
        }
      }
    }
  }

  sensitive_body = {
    properties = {
      appLogsConfiguration = {
        logAnalyticsConfiguration = {
          sharedKey = ephemeral.azapi_resource_action.logs_keys.output.shared_key
        }
      }
    }
  }
  # Sent again only when this changes, such as after rotating the workspace's keys.
  sensitive_body_version = {
    "properties.appLogsConfiguration.logAnalyticsConfiguration.sharedKey" = "1"
  }
}
