output "windows_security_group_id" {
  value = aws_security_group.windows.id
}

output "endpoint_security_group_id" {
  value = aws_security_group.endpoints.id
}
