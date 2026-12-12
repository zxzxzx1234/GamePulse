output "app_rg" {
  value = azurerm_resource_group.app.name
}

output "web_name" {
  value = azurerm_linux_web_app.web.name
}

output "web_url" {
  value = "https://${azurerm_linux_web_app.web.default_hostname}"
}

output "web_principal_id" {
  value = azurerm_linux_web_app.web.identity[0].principal_id
}

output "processor_name" {
  value = azurerm_function_app_flex_consumption.processor.name
}

output "processor_principal_id" {
  value = azurerm_function_app_flex_consumption.processor.identity[0].principal_id
}

output "sql_server_name" {
  value = azurerm_mssql_server.main.name
}

output "sql_fqdn" {
  value = azurerm_mssql_server.main.fully_qualified_domain_name
}

output "sql_db_name" {
  value = azurerm_mssql_database.main.name
}

output "key_vault_name" {
  value = azurerm_key_vault.main.name
}
