variable "enable_paid_resources" {
  type        = bool
  default     = false
  description = "Must be true before any AWS resource is created."
}

variable "cost_approval" {
  type        = string
  default     = ""
  description = "Set to I-approve-the-estimated-lab-cost after reading the cost section."

  validation {
    condition     = !var.enable_paid_resources || var.cost_approval == "I-approve-the-estimated-lab-cost"
    error_message = "Set cost_approval to I-approve-the-estimated-lab-cost before creating lab infrastructure."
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
  default = "10.40.0.0/16"
}

variable "public_subnet_cidr" {
  type    = string
  default = "10.40.1.0/24"
}

variable "private_subnet_cidr" {
  type    = string
  default = "10.40.2.0/24"
}

variable "key_name" {
  type    = string
  default = ""

  validation {
    condition     = !var.enable_paid_resources || length(var.key_name) > 0
    error_message = "Set key_name to an existing EC2 key pair before creating the Windows instance."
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
  type    = bool
  default = true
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
  type    = bool
  default = false
}

variable "enable_ssm_endpoints" {
  type    = bool
  default = false
}

variable "allow_sql_from_vpc" {
  type    = bool
  default = false
}

variable "instance_type" {
  type    = string
  default = "t3.large"
}

variable "root_volume_gb" {
  type    = number
  default = 60

  validation {
    condition     = var.root_volume_gb >= 40 && var.root_volume_gb <= 200
    error_message = "Keep the root volume between 40 and 200 GB."
  }
}

variable "budget_usd" {
  type    = number
  default = 25
}

variable "budget_notification_email" {
  type    = string
  default = ""
}

check "ingress_has_an_admin_cidr" {
  assert {
    condition     = (!var.enable_rdp && !var.enable_https_ingress) || length(var.admin_cidr) > 0
    error_message = "enable_rdp and enable_https_ingress require admin_cidr."
  }
}
