variable "subscription_id" {
  type        = string
  description = "Azure subscription for Mission Control and the projects it reads."
}

variable "tenant_id" {
  type        = string
  description = "Entra tenant for the resources and the sign-in."
}

variable "owner_object_id" {
  type        = string
  description = "The owner's object ID in the tenant: the only account that can sign in."
}

variable "location" {
  type    = string
  default = "eastus2"
}

variable "resource_group_name" {
  type = string
}

variable "app_name" {
  type = string
}

variable "vault_name" {
  type = string
}

variable "github_subject" {
  type        = string
  description = "The OIDC subject of this repo's main branch, which deploys the image."
}

variable "image" {
  type        = string
  description = "Image of the latest healthy revision, or a pushed GHCR image for a new app."
}
