variable "name" {
  type = string
}

variable "vpc_id" {
  type = string
}

variable "admin_cidr" {
  type = string
}

variable "enable_rdp" {
  type = bool
}

variable "enable_https_ingress" {
  type = bool
}

variable "sql_ingress_cidr" {
  type = string

  validation {
    condition     = var.sql_ingress_cidr == "" || can(regex("^(10\\.|192\\.168\\.|172\\.(1[6-9]|2[0-9]|3[0-1])\\.)", var.sql_ingress_cidr))
    error_message = "SQL Server ingress must be a private CIDR. Public 1433 is not allowed."
  }
}
