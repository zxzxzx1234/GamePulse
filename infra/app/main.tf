data "terraform_remote_state" "core" {
  backend = "azurerm"
  config = {
    resource_group_name  = "rg-gamepulse-core"
    storage_account_name = "stgamepulse${var.suffix}"
    container_name       = "tfstate"
    key                  = "core.tfstate"
    use_azuread_auth     = true
  }
}

locals {
  core       = data.terraform_remote_state.core.outputs
  app_rg     = "rg-gamepulse-app"
  web_name   = "app-gamepulse-${var.suffix}"
  func_name  = "func-gamepulse-processor-${var.suffix}"
  sql_name   = "sql-gamepulse-${var.suffix}"
  db_name    = "sqldb-gamepulse"
  kv_name    = "kv-gamepulse-${var.suffix}"
  secret     = "EntraClientSecret"
  containers = { for c in ["raw", "config", "azure-webjobs-hosts", "azure-webjobs-secrets"] : c => "${local.core.storage_account_id}/blobServices/default/containers/${c}" }
  db_conn    = "Server=tcp:${azurerm_mssql_server.main.fully_qualified_domain_name},1433;Database=${local.db_name};Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60"
}

resource "azurerm_resource_group" "app" {
  name     = local.app_rg
  location = var.location
}

resource "azurerm_virtual_network" "main" {
  name                = "vnet-gamepulse"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
  address_space       = ["10.20.0.0/16"]
}

resource "azurerm_subnet" "app" {
  name                            = "snet-app"
  resource_group_name             = azurerm_resource_group.app.name
  virtual_network_name            = azurerm_virtual_network.main.name
  address_prefixes                = ["10.20.1.0/24"]
  default_outbound_access_enabled = true

  delegation {
    name = "web"
    service_delegation {
      name    = "Microsoft.Web/serverFarms"
      actions = ["Microsoft.Network/virtualNetworks/subnets/action"]
    }
  }
}

resource "azurerm_subnet" "func" {
  name                            = "snet-func"
  resource_group_name             = azurerm_resource_group.app.name
  virtual_network_name            = azurerm_virtual_network.main.name
  address_prefixes                = ["10.20.2.0/24"]
  default_outbound_access_enabled = true

  delegation {
    name = "flex"
    service_delegation {
      name    = "Microsoft.App/environments"
      actions = ["Microsoft.Network/virtualNetworks/subnets/join/action"]
    }
  }
}

resource "azurerm_subnet" "pe" {
  name                              = "snet-pe"
  resource_group_name               = azurerm_resource_group.app.name
  virtual_network_name              = azurerm_virtual_network.main.name
  address_prefixes                  = ["10.20.3.0/24"]
  default_outbound_access_enabled   = false
  private_endpoint_network_policies = "Enabled"
}

resource "azurerm_network_security_group" "app" {
  name                = "nsg-snet-app"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
}

resource "azurerm_network_security_group" "func" {
  name                = "nsg-snet-func"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
}

resource "azurerm_network_security_group" "pe" {
  name                = "nsg-snet-pe"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location

  security_rule {
    name                       = "allow-sql-from-apps"
    priority                   = 100
    direction                  = "Inbound"
    access                     = "Allow"
    protocol                   = "Tcp"
    source_address_prefixes    = concat(azurerm_subnet.app.address_prefixes, azurerm_subnet.func.address_prefixes)
    source_port_range          = "*"
    destination_address_prefix = "*"
    destination_port_range     = "1433"
  }

  security_rule {
    name                       = "allow-kv-from-apps"
    priority                   = 110
    direction                  = "Inbound"
    access                     = "Allow"
    protocol                   = "Tcp"
    source_address_prefixes    = concat(azurerm_subnet.app.address_prefixes, azurerm_subnet.func.address_prefixes)
    source_port_range          = "*"
    destination_address_prefix = "*"
    destination_port_range     = "443"
  }

  security_rule {
    name                       = "deny-other-inbound"
    priority                   = 4000
    direction                  = "Inbound"
    access                     = "Deny"
    protocol                   = "*"
    source_address_prefix      = "*"
    source_port_range          = "*"
    destination_address_prefix = "*"
    destination_port_range     = "*"
  }
}

resource "azurerm_subnet_network_security_group_association" "app" {
  subnet_id                 = azurerm_subnet.app.id
  network_security_group_id = azurerm_network_security_group.app.id
}

resource "azurerm_subnet_network_security_group_association" "func" {
  subnet_id                 = azurerm_subnet.func.id
  network_security_group_id = azurerm_network_security_group.func.id
}

resource "azurerm_subnet_network_security_group_association" "pe" {
  subnet_id                 = azurerm_subnet.pe.id
  network_security_group_id = azurerm_network_security_group.pe.id
}

resource "azurerm_private_dns_zone" "z" {
  for_each            = toset(["privatelink.database.windows.net", "privatelink.vaultcore.azure.net"])
  name                = each.value
  resource_group_name = azurerm_resource_group.app.name
}

resource "azurerm_private_dns_zone_virtual_network_link" "z" {
  for_each              = azurerm_private_dns_zone.z
  name                  = "link-vnet-gamepulse"
  resource_group_name   = azurerm_resource_group.app.name
  private_dns_zone_name = each.value.name
  virtual_network_id    = azurerm_virtual_network.main.id
}

resource "azurerm_mssql_server" "main" {
  name                          = local.sql_name
  resource_group_name           = azurerm_resource_group.app.name
  location                      = var.location
  version                       = "12.0"
  minimum_tls_version           = "1.2"
  public_network_access_enabled = false

  azuread_administrator {
    login_username              = "gamepulse-admin"
    object_id                   = var.user_object_id
    tenant_id                   = var.entra_tenant_id
    azuread_authentication_only = true
  }
}

resource "azurerm_mssql_database" "main" {
  name                        = local.db_name
  server_id                   = azurerm_mssql_server.main.id
  sku_name                    = "GP_S_Gen5_1"
  min_capacity                = 0.5
  auto_pause_delay_in_minutes = 60
  max_size_gb                 = 5
  zone_redundant              = false
  storage_account_type        = "Local"
}

resource "azurerm_key_vault" "main" {
  name                          = local.kv_name
  resource_group_name           = azurerm_resource_group.app.name
  location                      = var.location
  tenant_id                     = var.entra_tenant_id
  sku_name                      = "standard"
  rbac_authorization_enabled    = true
  public_network_access_enabled = false
  purge_protection_enabled      = false
  soft_delete_retention_days    = 7

  network_acls {
    default_action = "Deny"
    bypass         = "None"
  }
}

resource "azapi_resource_action" "client_secret" {
  type        = "Microsoft.KeyVault/vaults/secrets@2023-07-01"
  resource_id = "${azurerm_key_vault.main.id}/secrets/${local.secret}"
  method      = "PUT"
  sensitive_body = {
    properties = {
      value = var.entra_client_secret
    }
  }
}

resource "azurerm_private_endpoint" "sql" {
  name                = "pe-sql-gamepulse"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
  subnet_id           = azurerm_subnet.pe.id

  private_service_connection {
    name                           = "sql"
    private_connection_resource_id = azurerm_mssql_server.main.id
    subresource_names              = ["sqlServer"]
    is_manual_connection           = false
  }

  private_dns_zone_group {
    name                 = "default"
    private_dns_zone_ids = [azurerm_private_dns_zone.z["privatelink.database.windows.net"].id]
  }
}

resource "azurerm_private_endpoint" "kv" {
  name                = "pe-kv-gamepulse"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
  subnet_id           = azurerm_subnet.pe.id

  private_service_connection {
    name                           = "kv"
    private_connection_resource_id = azurerm_key_vault.main.id
    subresource_names              = ["vault"]
    is_manual_connection           = false
  }

  private_dns_zone_group {
    name                 = "default"
    private_dns_zone_ids = [azurerm_private_dns_zone.z["privatelink.vaultcore.azure.net"].id]
  }
}

resource "azurerm_service_plan" "web" {
  name                = "asp-gamepulse-web-${var.suffix}"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
  os_type             = "Linux"
  sku_name            = "B1"
}

resource "azurerm_linux_web_app" "web" {
  name                                           = local.web_name
  resource_group_name                            = azurerm_resource_group.app.name
  location                                       = var.location
  service_plan_id                                = azurerm_service_plan.web.id
  https_only                                     = true
  virtual_network_subnet_id                      = azurerm_subnet.app.id
  ftp_publish_basic_authentication_enabled       = false
  webdeploy_publish_basic_authentication_enabled = false

  identity {
    type = "SystemAssigned"
  }

  site_config {
    always_on                         = true
    minimum_tls_version               = "1.2"
    ftps_state                        = "Disabled"
    http2_enabled                     = true
    vnet_route_all_enabled            = true
    health_check_path                 = "/api/health"
    health_check_eviction_time_in_min = 10

    application_stack {
      dotnet_version = "10.0"
    }
  }

  app_settings = {
    "AzureAd__TenantId"                   = var.entra_tenant_id
    "AzureAd__ClientId"                   = var.entra_client_id
    "AzureAd__ClientSecret"               = "@Microsoft.KeyVault(VaultName=${local.kv_name};SecretName=${local.secret})"
    "Storage__BlobUri"                    = local.core.blob_endpoint
    "ServiceBus__fullyQualifiedNamespace" = local.core.servicebus_namespace
    "ASPNETCORE_FORWARDEDHEADERS_ENABLED" = "true"
  }

  connection_string {
    name  = "Db"
    type  = "SQLAzure"
    value = local.db_conn
  }

  depends_on = [azurerm_private_endpoint.kv, azurerm_private_endpoint.sql, azapi_resource_action.client_secret]
}

resource "azurerm_storage_container" "deploy_processor" {
  name               = "deploy-processor"
  storage_account_id = local.core.storage_account_id
}

resource "azurerm_service_plan" "func" {
  name                = "asp-gamepulse-processor-${var.suffix}"
  resource_group_name = azurerm_resource_group.app.name
  location            = var.location
  os_type             = "Linux"
  sku_name            = "FC1"
}

resource "azurerm_function_app_flex_consumption" "processor" {
  name                      = local.func_name
  resource_group_name       = azurerm_resource_group.app.name
  location                  = var.location
  service_plan_id           = azurerm_service_plan.func.id
  https_only                = true
  virtual_network_subnet_id = azurerm_subnet.func.id

  storage_container_type      = "blobContainer"
  storage_container_endpoint  = "${local.core.blob_endpoint}${azurerm_storage_container.deploy_processor.name}"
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
    application_insights_connection_string = local.core.appinsights_connection_string
  }

  app_settings = {
    "AzureWebJobsStorage__accountName"    = local.core.storage_account_name
    "Storage__BlobUri"                    = local.core.blob_endpoint
    "ServiceBus__fullyQualifiedNamespace" = local.core.servicebus_namespace
    "ConnectionStrings__Db"               = local.db_conn
  }

  depends_on = [azurerm_private_endpoint.sql]
}

locals {
  web_id    = azurerm_linux_web_app.web.identity[0].principal_id
  func_id   = azurerm_function_app_flex_consumption.processor.identity[0].principal_id
  github_id = try(local.core.github_principal_id, "")

  github_roles = local.github_id == "" ? {} : {
    github_web  = { who = local.github_id, role = "Website Contributor", scope = azurerm_linux_web_app.web.id }
    github_func = { who = local.github_id, role = "Website Contributor", scope = azurerm_function_app_flex_consumption.processor.id }
    github_rg   = { who = local.github_id, role = "Reader", scope = azurerm_resource_group.app.id }
  }

  roles = merge(local.github_roles, {
    web_config        = { who = local.web_id, role = "Storage Blob Data Contributor", scope = local.containers["config"] }
    web_requests      = { who = local.web_id, role = "Azure Service Bus Data Sender", scope = local.core.queue_ids["collect-requests"] }
    web_secret        = { who = local.web_id, role = "Key Vault Secrets User", scope = "${azurerm_key_vault.main.id}/secrets/${local.secret}" }
    func_raw          = { who = local.func_id, role = "Storage Blob Data Reader", scope = local.containers["raw"] }
    func_config       = { who = local.func_id, role = "Storage Blob Data Reader", scope = local.containers["config"] }
    func_hosts        = { who = local.func_id, role = "Storage Blob Data Owner", scope = local.containers["azure-webjobs-hosts"] }
    func_secrets      = { who = local.func_id, role = "Storage Blob Data Owner", scope = local.containers["azure-webjobs-secrets"] }
    func_deploy       = { who = local.func_id, role = "Storage Blob Data Owner", scope = azurerm_storage_container.deploy_processor.id }
    func_snapshots    = { who = local.func_id, role = "Azure Service Bus Data Receiver", scope = local.core.queue_ids["snapshots"] }
    func_alerts_read  = { who = local.func_id, role = "Azure Service Bus Data Receiver", scope = local.core.queue_ids["alert-checks"] }
    func_alerts_write = { who = local.func_id, role = "Azure Service Bus Data Sender", scope = local.core.queue_ids["alert-checks"] }
  })
}

resource "azurerm_role_assignment" "app" {
  for_each             = local.roles
  principal_id         = each.value.who
  principal_type       = "ServicePrincipal"
  role_definition_name = each.value.role
  scope                = each.value.scope
  depends_on           = [azapi_resource_action.client_secret]
}
