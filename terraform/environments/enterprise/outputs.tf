output "status" {
  value = var.enable_paid_resources ? "Enterprise reference resources are enabled. This stack does not install OpenShift." : "Paid resources are disabled. Apply creates nothing."
}

output "instance_id" {
  value = try(module.servicedesk[0].instance_id, null)
}

output "private_ip" {
  value = try(module.servicedesk[0].private_ip, null)
}

output "vpc_id" {
  value = try(module.servicedesk[0].vpc_id, null)
}

output "log_group_name" {
  value = try(module.servicedesk[0].log_group_name, null)
}
