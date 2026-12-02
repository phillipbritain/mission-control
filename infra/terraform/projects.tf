# Each project in projects.json gives the reader identity read-only roles on its resource group, in
# Mission Control's subscription: adding a project to the file is all it takes (README).
locals {
  projects = jsondecode(file("${path.module}/../../projects.json")).projects

  reader_roles = ["Reader", "Monitoring Reader", "Log Analytics Reader", "Cost Management Reader"]

  project_roles = {
    for pair in setproduct(local.projects, local.reader_roles) :
    "${pair[0].name} ${pair[1]}" => { resource_group = pair[0].resourceGroup, role = pair[1] }
  }
}

data "azurerm_resource_group" "project" {
  for_each = toset([for project in local.projects : project.resourceGroup])
  name     = each.value
}

resource "azurerm_role_assignment" "project" {
  for_each = local.project_roles

  scope                = replace(data.azurerm_resource_group.project[each.value.resource_group].id, local.lowercase_resource_groups.from, local.lowercase_resource_groups.to)
  role_definition_name = each.value.role
  principal_id         = azurerm_user_assigned_identity.reader.principal_id
  principal_type       = "ServicePrincipal"
}
