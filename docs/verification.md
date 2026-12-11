# Verification

Status recorded on 11 December 2026 for `main` at `d07e02f`. This file lists what passed, what still has to be fixed, and the next steps. A green check here is only a check that was actually run.

## Current status

The public repository is https://github.com/alex-rahi/ServiceDesk. The portfolio demonstration is published at https://alex-rahi.github.io/ServiceDesk/.

Working and checked:

- The portal, API, and worker compile. `dotnet test` passed 30 tests on this workstation and again in GitHub Actions.
- Terraform lab and enterprise configurations validate. Apply stays off until `enable_paid_resources` and the exact cost-approval string are set.
- CI on `d07e02f` succeeded: build and test, Terraform format and validate, repository scan, and API image build plus Trivy scan. Run: https://github.com/alex-rahi/ServiceDesk/actions/runs/48835034727
- The browser demonstration deployed after GitHub Pages was enabled. Run: https://github.com/alex-rahi/ServiceDesk/actions/runs/48834507407
- Local browser checks covered employee and agent sign-in, ticket creation, comments, search, hidden internal notes, measured health, and the simulated incident recovery on the static demo.

The container image is built in CI and is not pushed. Publishing stays off until the repository variable `ENABLE_IMAGE_PUBLISH` is set to `true`.

## Still to fix

- GitHub Actions warns that `actions/checkout@v4`, `actions/setup-dotnet@v4`, `hashicorp/setup-terraform@v3`, the Docker actions, and `actions/deploy-pages@v4` target Node.js 20. The jobs pass because the runner forces Node.js 24. Move those actions to releases that run on Node.js 24.
- The Windows Service heartbeat has not been observed. During the local portal check the worker was stopped, so Infrastructure correctly showed Windows Service as Not reported. Start the worker against the local database and confirm the status becomes Healthy.
- PowerShell has not been executed. This workstation has no Windows PowerShell 5.1 host, so the IIS, SQL Express, service-registration, and lab-exercise scripts are untested, including the `web.config` edit in `Publish-ServiceDeskWeb.ps1`.
- OpenShift has not been deployed. The manifests pass Trivy misconfiguration checks, and no `oc apply`, route, or probe has been run against a cluster.
- SQL Server Express has not been installed. Production connectivity, port 1433, backup, and restore are documented and untested.
- AWS has not been applied. There is no EC2 instance, CloudWatch agent, budget notification, or Systems Manager session from this project.
- The eight runbook exercises are written. Only the simulated IIS failure on the GitHub Pages demo was clicked through. The live Windows, OpenShift, SQL, Terraform drift, and failed-deployment exercises still need a host.

## Next steps

1. Bump the Actions that warn about Node.js 20 and confirm CI stays green.
2. Run `dotnet run` in `application/worker-service` with the API and portal, then reload Infrastructure and record the heartbeat result.
3. On a Windows Server 2022 host, run the scripts in `powershell/installation` and `powershell/deployment`, then the exercises in `runbooks/exercises.md` that target IIS, the worker, and SQL Express.
4. Build the API image, push it to a registry you control, and apply `openshift/overlays/sandbox` with `oc`. Confirm the route, readiness probe, and a login. Use the SQLite overlay on the Developer Sandbox. Keep SQL Server on a private address.
5. When you want the AWS lab, set `enable_paid_resources` and `cost_approval` to the exact approval string, review `terraform plan`, then apply in `terraform/environments/lab`. Leave NAT and SSM interface endpoints off unless the instance is private. Destroy the lab when the demonstration is finished.
6. Leave the enterprise stack for after the lab path works. It adds private networking and a larger budget, and it does not install OpenShift.

## Passed locally

## Passed locally

`dotnet test ServiceDesk.sln` completed with 0 failed, 30 passed, 0 skipped. The suite covers workflow rules, password hashing, ticket isolation, overdue detection, and the API through `WebApplicationFactory`.

`dotnet build ServiceDesk.sln` completed with 0 warnings and 0 errors.

`terraform validate` in `terraform/environments/lab` and `terraform/environments/enterprise` each printed `Success! The configuration is valid.` Provider `hashicorp/aws` 5.100.0. No apply was run. With the default variables, apply would create no billed resources.

The API on `http://127.0.0.1:5080` returned HTTP 200 for `/health/live` and `/health/ready`. The portal on `http://127.0.0.1:5081` returned HTTP 200 for `/Account/Login`. The static demonstration on `http://127.0.0.1:8088` returned HTTP 200.

## Browser

The portal and the static demonstration were exercised in a browser, not only loaded.

Portal, local SQLite, development seed:

- Jordan Lee (employee) signed in, saw only that account's tickets, and had no Infrastructure link.
- Created SD-1060, "Laptop dock drops the second display," and added a comment. The comment and the Created history entry both appeared.
- Sam Patel (agent) signed in, saw tickets from other requesters, and opened Infrastructure.
- The health page reported Data origin Measured. The API process and the SQLite `SELECT 1` check were Healthy. Windows Service was Not reported (the worker was not running). IIS, deployment revision, and the OpenShift probe were Not configured. Recent incidents listed overdue ticket SLAs. The page did not show invented CPU or cloud metrics.
- Sam added an internal note on SD-1060. After signing back in as Jordan, that note and the "Internal comment added" history line were absent.
- Searching tickets for `dock` returned one row, SD-1060.

Static demonstration at `http://127.0.0.1:8088` (browser storage only):

- Sam Patel signed in. The page states that tickets stay in the browser and that infrastructure readings are simulated.
- "IIS app pool failure" set the simulated IIS portal to Unhealthy and showed the recovery steps. "Mark recovered" returned it to Healthy.
- A new ticket, "Conference phone drops from the wireless network," was created in the browser as SD-1060. That number is independent of the portal database.

Screenshots from this session are in `docs/screenshots/`. They show the local portal and the simulated health page. They are not pictures of AWS, OpenShift, IIS, or SQL Server Express.

## Timestamp correction found during the browser pass

SQLite returns `datetime` values with `DateTimeKind.Unspecified`. The portal called `ToUniversalTime()` on those values, which .NET treats as local time, so a 16:44 UTC instant was labeled 21:44 UTC on a machine in UTC−5. `UtcStamp` now keeps an unspecified clock time as UTC, and the API and portal JSON converters write that instant with a UTC offset. After rebuilding and restarting both processes, SD-1060 displayed opened 2026-12-11 16:44 UTC, which matches the time it was created.

## Not run

These need accounts, credentials, or a Windows host that were not available. They were not executed, and this project does not claim they succeeded.

- `terraform apply` or `terraform destroy` against AWS
- EC2, VPC, CloudWatch, budgets, or Systems Manager in a live account
- Windows Server, IIS, the .NET hosting bundle, and the PowerShell scripts
- SQL Server Express installation, TCP 1433, backup, or restore
- OpenShift (`oc apply`, routes, probes, or rollback)
- The worker process, so the portal correctly reported the Windows Service as Not reported

GitHub Actions later ran on the public repository. The current result is in the status section above. `docker build` and Trivy ran inside the image job on `d07e02f`. They have not been run again on this workstation.
