# Troubleshooting exercises

These exercises are procedures. This repository does not record fabricated outcomes. Run each one in a lab and write down what you actually observe. Stop an exercise if it would affect a system outside your control.

The local API and portal can be exercised on any machine with the .NET SDK. The IIS, Windows Service, OpenShift, SQL Server, Terraform, and GitHub Actions exercises need those systems.

## 1. IIS application pool failure and recovery

Symptoms: the site returns HTTP 503, `Get-WebAppPoolState` shows Stopped, and WAS event 5011 or 5002 may appear.

Diagnose:

```powershell
.\powershell\troubleshooting\Get-ServiceDeskHealth.ps1
.\powershell\troubleshooting\Get-EventLogs.ps1
```

Lab cause: stop the pool.

```powershell
.\powershell\troubleshooting\Invoke-LabExercise.ps1 -Exercise IisAppPoolFailure
```

Resolution:

```powershell
.\powershell\troubleshooting\Invoke-LabExercise.ps1 -Exercise IisAppPoolRecovery
```

`Repair-IisAppPool.ps1` starts the pool and requests `http://127.0.0.1:8080/health/live`. Verification is an HTTP 200 from that script, not a screenshot prepared in advance.

## 2. Windows Service failure and recovery

Symptoms: the infrastructure page reports Windows Service as NotReported or Unhealthy, and `Get-Service ServiceDeskWorker` is Stopped.

Diagnose:

```powershell
Get-Service ServiceDeskWorker
.\powershell\troubleshooting\Get-EventLogs.ps1
```

Lab cause:

```powershell
.\powershell\troubleshooting\Invoke-LabExercise.ps1 -Exercise WorkerFailure
```

Resolution:

```powershell
.\powershell\troubleshooting\Invoke-LabExercise.ps1 -Exercise WorkerRecovery
```

Verification: the service status is Running, and after one worker interval the API infrastructure payload reports a fresh heartbeat. If the database is down, the worker logs the exception and the heartbeat may also fail. That is a database problem, not a successful recovery.

## 3. OpenShift API deployment failure and rollback

Symptoms: `oc rollout status` times out, pods are not Ready, or the route returns a non-200 readiness response.

Diagnose:

```bash
oc get pods -l app=servicedesk-api
oc describe pod -l app=servicedesk-api
oc logs deployment/servicedesk-api --previous
```

The file `openshift/exercises/bad-probe-deployment.yaml` is a lab manifest with a readiness path the API does not serve. Apply it only in a namespace you control, observe the unready pod, then delete it.

Resolution for a failed rollout of the real deployment:

```bash
oc rollout undo deployment/servicedesk-api
oc rollout status deployment/servicedesk-api
```

The GitHub workflow `openshift-deploy.yml` runs that undo when `oc rollout status` fails. Verification is `curl` against `https://<route>/health/ready` returning HTTP 200.

## 4. OpenShift Service connectivity failure

Symptoms: the route or service connection fails, while the pod is Running. `oc get endpoints servicedesk-api` shows no addresses.

Diagnose:

```bash
oc get svc,endpoints,pods -l app=servicedesk-api
oc describe svc servicedesk-api
```

Lab cause: `openshift/exercises/bad-selector-service.yaml` selects `app=servicedesk-api-missing`.

Resolution: the Service selector must be `app: servicedesk-api`, matching the pod label. Reapply `openshift/base/service.yaml` or correct the selector, then confirm endpoints list the pod IP and port 8080.

Verification: from a debug pod, `curl http://servicedesk-api:8080/health/live` returns `ok`.

## 5. SQL Server authentication failure

Symptoms: the API readiness check is Unhealthy and the SQL exception number is 18456. The message says the login failed. It does not mean the port is closed.

Diagnose:

```powershell
.\powershell\troubleshooting\Test-SqlConnectivity.ps1 -ConnectionString (Read-Host -AsSecureString 'Connection string')
```

Do not paste the connection string into a ticket or a log. The script redacts `Password=`.

Resolution: confirm the login and database user from `database/create-runtime-user.sql`, then replace the OpenShift secret or the worker `appsettings.Production.json` and restart the API pods or the Windows Service. A wrong password in a lab is the cause. The fix is the correct secret, not granting sysadmin.

Verification: `SELECT 1` succeeds and `/health/ready` returns HTTP 200.

## 6. SQL Server connectivity timeout

Symptoms: the client waits until `Connect Timeout` and reports a network error or error 258, rather than error 18456.

Diagnose:

```powershell
Test-NetConnection <private-sql-host> -Port 1433
.\powershell\troubleshooting\Test-SqlConnectivity.ps1 -ConnectionString (Read-Host -AsSecureString) -ConnectTimeoutSeconds 5
```

Check, in order: the SQL service is running, TCP 1433 is enabled (`Configure-SqlServerTcp.ps1`), the Windows firewall allows only a private CIDR, and the AWS security group does not allow `0.0.0.0/0`. A timeout while the security group blocks the port is expected.

Resolution: restore the private path. For a laptop talking to the EC2 instance, use Systems Manager port forwarding to localhost. Do not add a public 1433 rule.

Verification: `Test-NetConnection` shows `TcpTestSucceeded : True` on the approved path, then `SELECT 1` succeeds.

## 7. Terraform drift

Symptoms: someone changed a tag, security group, or volume in the console. `terraform plan -detailed-exitcode` exits 2.

Diagnose, from `terraform/environments/lab` or `enterprise`:

```bash
terraform plan -detailed-exitcode
```

The plan output is the drift. This repository's default variable `enable_paid_resources` is false, so a fresh directory with no state plans no resources. Drift can be detected only where state already exists.

Resolution: either revert the console change or apply the reviewed plan. Applying creates or changes billed resources, so it requires the cost approval variable. The GitHub workflow `terraform-plan.yml` plans and does not apply.

Verification: a second plan exits 0.

## 8. Failed CI/CD deployment recovery

Symptoms: the GitHub Actions run is red. A failed test stops the build before an image is pushed. A failed OpenShift rollout is undone by `openshift-deploy.yml` when the status command fails.

Diagnose:

```bash
gh run list --workflow ci.yml
gh run view <run-id> --log-failed
```

Resolution: fix the failing test or configuration, push the fix, and rerun the workflow. If a bad image was deployed manually, set the deployment image back to the previous digest:

```bash
oc set image deployment/servicedesk-api api=<previous-image>
oc rollout status deployment/servicedesk-api
```

Verification: the new workflow run is green, or the restored deployment answers `/health/ready`. Do not mark a recovery successful until that check has been run.
