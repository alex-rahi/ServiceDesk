output "status" {
  value = var.enable_paid_resources ? "Lab resources are enabled. Read the plan, then apply only if the cost is approved." : "Paid resources are disabled. Apply creates nothing."
}

output "instance_id" {
  value = try(module.servicedesk[0].instance_id, null)
}

output "private_ip" {
  value = try(module.servicedesk[0].private_ip, null)
}

output "public_ip" {
  value = try(module.servicedesk[0].public_ip, null)
}

output "log_group_name" {
  value = try(module.servicedesk[0].log_group_name, null)
}
