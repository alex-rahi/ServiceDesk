variable "enable_paid_resources" {
  type        = bool
  default     = false
  description = "Must be true before any enterprise AWS resource is created. This stack does not install OpenShift."
}

variable "cost_approval" {
  type    = string
  default = ""

  validation {
    condition     = !var.enable_paid_resources || var.cost_approval == "I-approve-the-enterprise-reference-cost"
    error_message = "Set cost_approval to I-approve-the-enterprise-reference-cost before creating enterprise infrastructure."
  }
}

variable "aws_region" {
  type    = string
  default = "us-east-1"
}

variable "availability_zone" {
  type    = string
  default = "us-east-1a"
}

variable "vpc_cidr" {
  type    = string
  default = "10.50.0.0/16"
}

variable "public_subnet_cidr" {
  type    = string
  default = "10.50.1.0/24"
}

variable "private_subnet_cidr" {
  type    = string
  default = "10.50.11.0/24"
}

variable "key_name" {
  type    = string
  default = ""

  validation {
    condition     = !var.enable_paid_resources || length(var.key_name) > 0
    error_message = "Set key_name before creating the Windows instance."
  }
}

variable "admin_cidr" {
  type    = string
  default = ""

  validation {
    condition     = var.admin_cidr != "0.0.0.0/0"
    error_message = "Administrative access cannot be opened to the whole internet."
  }
}

variable "enable_public_ip" {
  type        = bool
  default     = false
  description = "Enterprise default keeps the Windows host private. Use Systems Manager endpoints or a NAT gateway for outbound access."
}

variable "enable_rdp" {
  type    = bool
  default = false
}

variable "enable_https_ingress" {
  type    = bool
  default = false
}

variable "enable_nat_gateway" {
  type        = bool
  default     = false
  description = "A NAT gateway has an hourly charge. Leave it off until outbound internet from the private subnet is required."
}

variable "enable_ssm_endpoints" {
  type        = bool
  default     = false
  description = "Interface endpoints have an hourly charge per endpoint. Enable them when the instance has no public IP."
}

variable "allow_sql_from_vpc" {
  type        = bool
  default     = true
  description = "Allows TCP 1433 only from the VPC CIDR, which must stay private."
}

variable "instance_type" {
  type    = string
  default = "t3.large"
}

variable "root_volume_gb" {
  type    = number
  default = 80

  validation {
    condition     = var.root_volume_gb >= 40 && var.root_volume_gb <= 500
    error_message = "Keep the root volume between 40 and 500 GB."
  }
}

variable "budget_usd" {
  type    = number
  default = 200
}

variable "budget_notification_email" {
  type    = string
  default = ""
}

check "private_host_can_be_managed" {
  assert {
    condition     = var.enable_public_ip || var.enable_ssm_endpoints || !var.enable_paid_resources
    error_message = "A private Windows host needs enable_ssm_endpoints or enable_public_ip so Systems Manager can reach it."
  }
}

check "ingress_has_an_admin_cidr" {
  assert {
    condition     = (!var.enable_rdp && !var.enable_https_ingress) || length(var.admin_cidr) > 0
    error_message = "enable_rdp and enable_https_ingress require admin_cidr."
  }
}
