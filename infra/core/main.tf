locals {
  storage_name    = "stgamepulse${var.suffix}"
  collector_name  = "func-gamepulse-collector-${var.suffix}"
  queues          = ["collect-requests", "snapshots", "alert-checks"]
  func_containers = ["azure-webjobs-hosts", "azure-webjobs-secrets", "deploy-collector"]
}

data "azurerm_resource_group" "core" {
  name = "rg-gamepulse-core"
}

import {
  to = azurerm_storage_account.main
  id = "${data.azurerm_resource_group.core.id}/providers/Microsoft.Storage/storageAccounts/${local.storage_name}"
}

resource "azurerm_storage_account" "main" {
  name                            = local.storage_name
  resource_group_name             = data.azurerm_resource_group.core.name
  location                        = var.location
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  account_kind                    = "StorageV2"
  min_tls_version                 = "TLS1_2"
  shared_access_key_enabled       = false
  allow_nested_items_to_be_public = false
  default_to_oauth_authentication = true

  blob_properties {
    delete_retention_policy {
      days = 7
    }
    container_delete_retention_policy {
      days = 7
    }
  }
}

resource "azurerm_storage_container" "raw" {
  name               = "raw"
  storage_account_id = azurerm_storage_account.main.id
}

resource "azurerm_storage_container" "config" {
  name               = "config"
  storage_account_id = azurerm_storage_account.main.id
}

resource "azurerm_storage_container" "func" {
  for_each           = toset(local.func_containers)
  name               = each.value
  storage_account_id = azurerm_storage_account.main.id
}

resource "azurerm_storage_management_policy" "main" {
  storage_account_id = azurerm_storage_account.main.id

  rule {
    name    = "raw-to-cool"
    enabled = true
    filters {
      prefix_match = ["raw/snapshots/"]
      blob_types   = ["blockBlob"]
    }
    actions {
      base_blob {
        tier_to_cool_after_days_since_modification_greater_than = 30
      }
    }
  }
}

resource "azurerm_servicebus_namespace" "main" {
  name                = "sb-gamepulse-${var.suffix}"
  resource_group_name = data.azurerm_resource_group.core.name
  location            = var.location
  sku                 = "Basic"
  local_auth_enabled  = false
  minimum_tls_version = "1.2"
}

resource "azurerm_servicebus_queue" "q" {
  for_each            = toset(local.queues)
  name                = each.value
  namespace_id        = azurerm_servicebus_namespace.main.id
  default_message_ttl = "P14D"
  max_delivery_count  = 5
}

resource "azurerm_log_analytics_workspace" "main" {
  name                = "log-gamepulse-${var.suffix}"
  resource_group_name = data.azurerm_resource_group.core.name
  location            = var.location
  sku                 = "PerGB2018"
  retention_in_days   = 30
  daily_quota_gb      = 0.2
}

resource "azurerm_application_insights" "main" {
  name                 = "appi-gamepulse-${var.suffix}"
  resource_group_name  = data.azurerm_resource_group.core.name
  location             = var.location
  workspace_id         = azurerm_log_analytics_workspace.main.id
  application_type     = "web"
  daily_data_cap_in_gb = 0.2
}

resource "azurerm_service_plan" "collector" {
  name                = "asp-gamepulse-collector-${var.suffix}"
  resource_group_name = data.azurerm_resource_group.core.name
  location            = var.location
  os_type             = "Linux"
  sku_name            = "FC1"
}

resource "azurerm_function_app_flex_consumption" "collector" {
  name                = local.collector_name
  resource_group_name = data.azurerm_resource_group.core.name
  location            = var.location
  service_plan_id     = azurerm_service_plan.collector.id
  https_only          = true

  storage_container_type      = "blobContainer"
  storage_container_endpoint  = "${azurerm_storage_account.main.primary_blob_endpoint}deploy-collector"
  storage_authentication_type = "SystemAssignedIdentity"

  runtime_name           = "dotnet-isolated"
  runtime_version        = "10.0"
  instance_memory_in_mb  = 512
  maximum_instance_count = 40

  webdeploy_publish_basic_authentication_enabled = false

  identity {
    type = "SystemAssigned"
  }

  site_config {
    application_insights_connection_string = azurerm_application_insights.main.connection_string
  }

  app_settings = {
    "AzureWebJobsStorage__accountName"    = azurerm_storage_account.main.name
    "Storage__BlobUri"                    = azurerm_storage_account.main.primary_blob_endpoint
    "ServiceBus__fullyQualifiedNamespace" = "${azurerm_servicebus_namespace.main.name}.servicebus.windows.net"
  }

  depends_on = [azurerm_storage_container.func]
}

locals {
  collector_id = azurerm_function_app_flex_consumption.collector.identity[0].principal_id

  collector_roles = {
    raw          = { role = "Storage Blob Data Contributor", scope = azurerm_storage_container.raw.id }
    config       = { role = "Storage Blob Data Contributor", scope = azurerm_storage_container.config.id }
    hosts        = { role = "Storage Blob Data Owner", scope = azurerm_storage_container.func["azure-webjobs-hosts"].id }
    secrets      = { role = "Storage Blob Data Owner", scope = azurerm_storage_container.func["azure-webjobs-secrets"].id }
    deploy       = { role = "Storage Blob Data Owner", scope = azurerm_storage_container.func["deploy-collector"].id }
    sb_snapshots = { role = "Azure Service Bus Data Sender", scope = azurerm_servicebus_queue.q["snapshots"].id }
    sb_requests  = { role = "Azure Service Bus Data Receiver", scope = azurerm_servicebus_queue.q["collect-requests"].id }
  }
}

resource "azurerm_role_assignment" "collector" {
  for_each             = local.collector_roles
  principal_id         = local.collector_id
  principal_type       = "ServicePrincipal"
  role_definition_name = each.value.role
  scope                = each.value.scope
}

resource "azurerm_role_assignment" "user_sb" {
  principal_id         = var.user_object_id
  principal_type       = "User"
  role_definition_name = "Azure Service Bus Data Owner"
  scope                = azurerm_servicebus_namespace.main.id
}

resource "azurerm_user_assigned_identity" "github" {
  name                = "id-gamepulse-github"
  resource_group_name = data.azurerm_resource_group.core.name
  location            = var.location
}

resource "azurerm_federated_identity_credential" "github_main" {
  name      = "github-production"
  parent_id = azurerm_user_assigned_identity.github.id
  issuer    = "https://token.actions.githubusercontent.com"
  audience  = ["api://AzureADTokenExchange"]
  subject   = "repo:${var.github_repo}:environment:production"
}

resource "azurerm_role_assignment" "github_collector" {
  principal_id         = azurerm_user_assigned_identity.github.principal_id
  principal_type       = "ServicePrincipal"
  role_definition_name = "Website Contributor"
  scope                = azurerm_function_app_flex_consumption.collector.id
}
