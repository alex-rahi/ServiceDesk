output "instance_id" {
  value = module.compute.instance_id
}

output "private_ip" {
  value = module.compute.private_ip
}

output "public_ip" {
  value = module.compute.public_ip
}

output "log_group_name" {
  value = module.monitoring.log_group_name
}

output "vpc_id" {
  value = module.network.vpc_id
}
