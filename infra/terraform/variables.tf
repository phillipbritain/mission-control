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

variable "digest_email" {
  type        = string
  description = "Email address that receives the weekly Mission Control digest."
}

variable "digest_cron" {
  type        = string
  default     = "0 13 * * 1"
  description = "Weekly UTC cron schedule for the digest Container Apps job (default: Mondays at 13:00 UTC)."
}
