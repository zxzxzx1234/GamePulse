output "storage_account_name" {
  value = azurerm_storage_account.main.name
}

output "storage_account_id" {
  value = azurerm_storage_account.main.id
}

output "blob_endpoint" {
  value = azurerm_storage_account.main.primary_blob_endpoint
}

output "servicebus_namespace" {
  value = "${azurerm_servicebus_namespace.main.name}.servicebus.windows.net"
}

output "servicebus_namespace_id" {
  value = azurerm_servicebus_namespace.main.id
}

output "queue_ids" {
  value = { for k, q in azurerm_servicebus_queue.q : k => q.id }
}

output "collector_name" {
  value = azurerm_function_app_flex_consumption.collector.name
}

output "log_analytics_id" {
  value = azurerm_log_analytics_workspace.main.id
}

output "github_client_id" {
  value = azurerm_user_assigned_identity.github.client_id
}

output "github_principal_id" {
  value = azurerm_user_assigned_identity.github.principal_id
}

output "appinsights_connection_string" {
  value     = azurerm_application_insights.main.connection_string
  sensitive = true
}
