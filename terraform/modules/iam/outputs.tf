output "instance_profile_name" {
  value = aws_iam_instance_profile.windows.name
}

output "role_name" {
  value = aws_iam_role.windows.name
}
