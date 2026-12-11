# Verification

Recorded on this workstation on 11 December 2026. These are the checks that actually ran. Nothing in this file is a stand-in for a cloud deployment.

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
- `docker build` and Trivy
- OpenShift (`oc apply`, routes, probes, or rollback)
- GitHub Actions workflows
- The worker process, so the portal correctly reported the Windows Service as Not reported
