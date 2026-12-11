module "network" {
  source              = "../network"
  name                = var.name
  vpc_cidr            = var.vpc_cidr
  public_subnet_cidr  = var.public_subnet_cidr
  private_subnet_cidr = var.private_subnet_cidr
  availability_zone   = var.availability_zone
  enable_nat_gateway  = var.enable_nat_gateway
}

data "aws_region" "current" {}

resource "aws_vpc_endpoint" "ssm" {
  for_each = var.enable_ssm_endpoints ? toset(["ssm", "ssmmessages", "ec2messages"]) : toset([])

  vpc_id              = module.network.vpc_id
  service_name        = "com.amazonaws.${data.aws_region.current.name}.${each.key}"
  vpc_endpoint_type   = "Interface"
  subnet_ids          = [module.network.private_subnet_id]
  security_group_ids  = [module.security.endpoint_security_group_id]
  private_dns_enabled = true

  tags = {
    Name = "${var.name}-${each.key}"
  }
}

module "security" {
  source               = "../security"
  name                 = var.name
  vpc_id               = module.network.vpc_id
  admin_cidr           = var.admin_cidr
  enable_rdp           = var.enable_rdp
  enable_https_ingress = var.enable_https_ingress
  sql_ingress_cidr     = var.allow_sql_from_vpc ? var.vpc_cidr : ""
}

module "iam" {
  source = "../iam"
  name   = var.name
}

module "compute" {
  source                = "../compute"
  name                  = var.name
  subnet_id             = var.enable_public_ip ? module.network.public_subnet_id : module.network.private_subnet_id
  security_group_id     = module.security.windows_security_group_id
  instance_profile_name = module.iam.instance_profile_name
  key_name              = var.key_name
  instance_type         = var.instance_type
  root_volume_gb        = var.root_volume_gb
  associate_public_ip   = var.enable_public_ip
}

module "monitoring" {
  source      = "../monitoring"
  name        = var.name
  instance_id = module.compute.instance_id
  alarm_email = var.budget_notification_email
}

module "budgets" {
  source             = "../budgets"
  name               = var.name
  limit_usd          = var.budget_usd
  notification_email = var.budget_notification_email
}
