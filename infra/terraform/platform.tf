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
}
