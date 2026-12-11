resource "aws_security_group" "windows" {
  name        = "${var.name}-windows"
  description = "Windows ServiceDesk host. Inbound administration is closed unless explicitly enabled."
  vpc_id      = var.vpc_id

  egress {
    description = "HTTPS for Systems Manager, Windows Update, and package downloads"
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  egress {
    description = "HTTP endpoints used by Windows Update redirects"
    from_port   = 80
    to_port     = 80
    protocol    = "tcp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  egress {
    description = "NTP"
    from_port   = 123
    to_port     = 123
    protocol    = "udp"
    cidr_blocks = ["0.0.0.0/0"]
  }

  tags = {
    Name = "${var.name}-windows"
  }
}

resource "aws_vpc_security_group_ingress_rule" "rdp" {
  count = var.enable_rdp ? 1 : 0

  security_group_id = aws_security_group.windows.id
  description       = "RDP from the approved administrator CIDR"
  cidr_ipv4         = var.admin_cidr
  from_port         = 3389
  to_port           = 3389
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_ingress_rule" "https" {
  count = var.enable_https_ingress ? 1 : 0

  security_group_id = aws_security_group.windows.id
  description       = "HTTPS portal from the approved administrator CIDR"
  cidr_ipv4         = var.admin_cidr
  from_port         = 443
  to_port           = 443
  ip_protocol       = "tcp"
}

resource "aws_vpc_security_group_ingress_rule" "sql" {
  count = var.sql_ingress_cidr == "" ? 0 : 1

  security_group_id = aws_security_group.windows.id
  description       = "SQL Server from a private application CIDR"
  cidr_ipv4         = var.sql_ingress_cidr
  from_port         = 1433
  to_port           = 1433
  ip_protocol       = "tcp"
}

resource "aws_security_group" "endpoints" {
  name        = "${var.name}-endpoints"
  description = "HTTPS from inside the VPC to Systems Manager endpoints"
  vpc_id      = var.vpc_id

  ingress {
    description = "HTTPS from the VPC"
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    cidr_blocks = [data.aws_vpc.this.cidr_block]
  }

  egress {
    from_port   = 443
    to_port     = 443
    protocol    = "tcp"
    cidr_blocks = [data.aws_vpc.this.cidr_block]
  }

  tags = {
    Name = "${var.name}-endpoints"
  }
}

data "aws_vpc" "this" {
  id = var.vpc_id
}
