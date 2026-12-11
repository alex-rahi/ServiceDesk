provider "aws" {
  region = var.aws_region

  default_tags {
    tags = {
      Project     = "servicedesk"
      Environment = "enterprise"
      ManagedBy   = "terraform"
    }
  }
}

module "servicedesk" {
  count  = var.enable_paid_resources ? 1 : 0
  source = "../../modules/stack"

  name                      = "servicedesk-enterprise"
  vpc_cidr                  = var.vpc_cidr
  public_subnet_cidr        = var.public_subnet_cidr
  private_subnet_cidr       = var.private_subnet_cidr
  availability_zone         = var.availability_zone
  enable_nat_gateway        = var.enable_nat_gateway
  enable_ssm_endpoints      = var.enable_ssm_endpoints
  admin_cidr                = var.admin_cidr
  enable_rdp                = var.enable_rdp
  enable_https_ingress      = var.enable_https_ingress
  allow_sql_from_vpc        = var.allow_sql_from_vpc
  key_name                  = var.key_name
  instance_type             = var.instance_type
  root_volume_gb            = var.root_volume_gb
  enable_public_ip          = var.enable_public_ip
  budget_usd                = var.budget_usd
  budget_notification_email = var.budget_notification_email
}
