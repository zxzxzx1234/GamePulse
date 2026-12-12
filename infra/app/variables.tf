variable "subscription_id" {
  type = string
}

variable "location" {
  type = string
}

variable "suffix" {
  type = string
}

variable "user_object_id" {
  type = string
}

variable "entra_tenant_id" {
  type = string
}

variable "entra_client_id" {
  type = string
}

variable "entra_client_secret" {
  type      = string
  sensitive = true
}
