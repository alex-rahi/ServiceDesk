data "aws_ami" "windows_2022" {
  most_recent = true
  owners      = ["amazon"]

  filter {
    name   = "name"
    values = ["Windows_Server-2022-English-Full-Base-*"]
  }

  filter {
    name   = "virtualization-type"
    values = ["hvm"]
  }
}

resource "aws_instance" "windows" {
  ami                         = data.aws_ami.windows_2022.id
  instance_type               = var.instance_type
  subnet_id                   = var.subnet_id
  vpc_security_group_ids      = [var.security_group_id]
  iam_instance_profile        = var.instance_profile_name
  key_name                    = var.key_name
  associate_public_ip_address = var.associate_public_ip
  monitoring                  = false

  metadata_options {
    http_endpoint = "enabled"
    http_tokens   = "required"
  }

  root_block_device {
    volume_type           = "gp3"
    volume_size           = var.root_volume_gb
    encrypted             = true
    delete_on_termination = true
  }

  user_data = <<-EOT
    <powershell>
    New-Item -ItemType Directory -Force -Path C:\ProgramData\ServiceDesk | Out-Null
    Set-Content -Path C:\ProgramData\ServiceDesk\bootstrap.txt -Value "Managed by Terraform. Install ServiceDesk with the repository PowerShell scripts."
    </powershell>
  EOT

  tags = {
    Name = "${var.name}-windows"
  }
}
