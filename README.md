# ServiceDesk

ServiceDesk is an IT service management portal for a fictional company, Helios Industrial. Employees open incidents. Agents assign and resolve them. Administrators manage the directory and review infrastructure health. The project is a working application plus the automation used to host it on Windows Server, OpenShift, and AWS.

The business case is the usual service desk loop: capture a request, apply a response target, keep a history, and show which platform component is actually down.

## Architecture

```mermaid
flowchart LR
  user[Browser]
  portal[ASP.NET Core portal on IIS]
  api[REST API on OpenShift]
  sql[(SQL Server Express)]
  worker[Windows Service]
  user --> portal --> api --> sql
  worker --> sql
```

The portal does not talk to the database. It keeps an HTTP-only session cookie and calls the API with a short-lived JWT. The API uses Entity Framework Core. The Windows Service scans for overdue tickets and writes notification rows. It does not send email.

Local development uses SQLite so the same code runs without SQL Server. Production configuration selects SQL Server. The OpenShift sandbox overlay can use SQLite on a volume when the cluster cannot reach a private SQL endpoint. That overlay is a connectivity fallback, not the primary design.

## Technology

| Area | Choice |
| --- | --- |
| Portal | ASP.NET Core MVC on .NET 10, hosted in IIS |
| API | ASP.NET Core, container image, OpenShift |
| Worker | .NET worker registered as a Windows Service |
| Data | EF Core, SQL Server Express, SQLite for local runs |
| Infrastructure | Terraform, AWS VPC, EC2 Windows Server 2022 |
| Delivery | GitHub Actions, Trivy, Docker |
| Portfolio demo | Static site for GitHub Pages |

## Local development

Install the .NET 10 SDK. From the repository root:

```bash
dotnet test ServiceDesk.sln
dotnet run --project application/api/ServiceDesk.Api.csproj
dotnet run --project application/frontend/ServiceDesk.Web.csproj
dotnet run --project application/worker-service/ServiceDesk.Worker.csproj
```

The API listens on `http://localhost:5080`. The portal listens on `http://localhost:5081`. Both use `application/../../database/servicedesk.local.db` when the working directory is the project directory. The database file is gitignored.

Development seed is controlled by `appsettings.Development.json`. The sign-in page lists the demonstration accounts when `Demo:ShowHints` is true. Those accounts are for a local demo. Do not use them on a shared server. Production refuses to start until `Auth__SigningKey` contains at least 32 bytes, and demonstration seed stays off unless you set it.

Run the static demonstration without the API:

```bash
python3 -m http.server 8088 --directory demo
```

Open `http://127.0.0.1:8088`. Tickets stay in the browser. Infrastructure readings on that page are simulated and labeled as simulated.

## Ticket behavior

Priorities are Low, Medium, High, and Critical. Response targets are 72, 24, 8, and 4 hours. Statuses are Open, In Progress, Pending, Resolved, and Closed. Employees see only their tickets, can comment, and can close a ticket after it is resolved. Agents and administrators assign work, change status, and add internal comments. Internal comments are omitted from employee responses. Searches are parameterized through EF Core. A search containing a quote is treated as text.

The worker marks each overdue active ticket once, writes a log notification, and records a heartbeat. Critical overdue tickets also get an escalation history row.

## AWS and Terraform

Configurations live in `terraform/environments/lab` and `terraform/environments/enterprise`. Modules cover the VPC, public and private subnets, route tables, internet gateway, security groups, the Windows instance, encrypted gp3, IMDSv2, an instance role for Systems Manager and the CloudWatch agent, log retention, alarms, and an optional budget.

`enable_paid_resources` defaults to false. Apply then creates nothing. Turning it on also requires `cost_approval` to match the phrase in that environment's variables. Copy `terraform.tfvars.example` to `terraform.tfvars`, which is gitignored.

```bash
cd terraform/environments/lab
terraform init
terraform fmt -check -recursive ../..
terraform validate
terraform plan
```

Plan needs AWS credentials. Validate does not. Do not apply until you have read the plan and accepted the cost. A remote state backend is not created automatically.

The lab instance can have a public address so Systems Manager works without paid VPC endpoints. Inbound RDP and HTTPS are off unless you set a specific administrator CIDR. `0.0.0.0/0` is rejected. NAT gateways and SSM interface endpoints are off by default because each one is billed hourly.

The enterprise stack uses a private subnet and allows SQL 1433 only from the VPC CIDR. It does not install OpenShift. An AWS-hosted OpenShift cluster, such as Red Hat OpenShift Service on AWS, is a separate contract and is not created by these files.

Drift detection is `terraform plan -detailed-exitcode`. Exit code 2 means the plan differs from state. Destroy with `terraform destroy` in the environment directory after you have confirmed the state file is the one you intend to remove.

## Windows Server and IIS

On Windows Server 2022, as Administrator:

```powershell
.\powershell\installation\Install-IisFeatures.ps1
.\powershell\installation\Install-DotNetHostingBundle.ps1 -InstallerPath C:\installers\dotnet-hosting-bundle.exe
.\powershell\deployment\Publish-ServiceDeskWeb.ps1 -RepoRoot C:\src\servicedesk-enterprise -ApiBaseUrl https://servicedesk-api.apps.example.com
```

The scripts skip work that is already done. The portal app pool uses No Managed Code and the in-process ASP.NET Core module. The pool identity receives read access to the site and modify access to the log folder. The only secret on the portal is none: it stores the API base URL.

Diagnose a 503 by checking the app pool state and WAS events. Diagnose a 500 by enabling the stdout log, which the publish script turns on under `logs\stdout`, and by reading Application events from `Get-EventLogs.ps1`. `Get-ResourceUtilization.ps1` prints CPU, memory, disk, and network counters.

These scripts were written for Windows PowerShell 5.1. They were not executed on Windows Server in this workspace.

## Windows Service

```powershell
.\powershell\deployment\Register-WorkerService.ps1 -RepoRoot C:\src\servicedesk-enterprise -SqlConnectionString (Read-Host -AsSecureString)
```

The service name is `ServiceDeskWorker`. Recovery restarts it three times. The SQL connection string is written to `appsettings.Production.json` and the file ACL is limited to SYSTEM and Administrators. The script does not print the string. Start, stop, and restart with `Get-Service`, `Stop-Service`, and `Repair-WorkerService.ps1`.

## OpenShift

Build from the repository root so the Dockerfile can see the shared projects:

```bash
docker build -f application/api/Dockerfile -t servicedesk-api:local .
```

The image listens on 8080, runs as a non-root user, and is group-writable so OpenShift can use an arbitrary UID. The deployment drops all capabilities, uses a read-only root filesystem, mounts an emptyDir at `/tmp`, and sets startup, readiness, and liveness probes.

Create the secret before the pods start. Do not commit the values.

```bash
oc create secret generic servicedesk-api-secrets \
  --from-literal=ConnectionStrings__SqlServer='Server=tcp:<private-host>,1433;Database=ServiceDesk;User Id=servicedesk;Password=<secret>;Encrypt=True;TrustServerCertificate=False' \
  --from-literal=Auth__SigningKey='<32 or more bytes>'
oc apply -k openshift/base
oc set image deployment/servicedesk-api api=servicedesk-api:local
oc rollout status deployment/servicedesk-api
```

For the Developer Sandbox, when a private route to SQL Server is not available:

```bash
oc apply -k openshift/overlays/sandbox
```

That overlay uses SQLite on a 1Gi claim and enables demonstration seed. The enterprise overlay raises requests and the autoscaler bounds. A network policy that allows only the OpenShift ingress is in `openshift/enterprise/network-policy.yaml` and is not applied by default.

Horizontal pod autoscaling is in the base manifests. Some sandboxes reject it. Delete the HPA if the project quota does not allow it, and record that result rather than treating the delete as a failed application.

`openshift/exercises/` contains manifests that are intentionally wrong. They are not part of the kustomize build.

## SQL Server

Install and TCP configuration:

```powershell
.\powershell\installation\Install-SqlServerExpress.ps1 -InstallerPath C:\installers\SQLEXPR.exe -SaPassword (Read-Host -AsSecureString)
.\powershell\installation\Configure-SqlServerTcp.ps1 -RemoteCidr 10.40.0.0/16
```

The TCP script refuses `0.0.0.0/0`. Create the runtime login with a password supplied to `sqlcmd`, then apply the schema:

```bash
sqlcmd -S localhost\SQLEXPRESS -E -v DbPassword="<secret>" -i database/create-runtime-user.sql
sqlcmd -S localhost\SQLEXPRESS -E -d ServiceDesk -i database/schema.sql
```

`schema.sql` is the idempotent script generated from the EF Core migration `InitialCreate`. The runtime login is `db_datareader` and `db_datawriter`, not sysadmin. Connection strings use `Encrypt=True`. Set `TrustServerCertificate=True` only for a local instance that does not have a trusted certificate.

The API enables SQL retry and a 30 second command timeout. Health checks run `SELECT 1` with a 5 second command timeout. Login failures are SQL error 18456. Timeouts are a network or TCP problem and are covered in `runbooks/exercises.md`.

Back up with `BACKUP DATABASE ServiceDesk TO DISK = 'C:\backup\ServiceDesk.bak' WITH INIT, CHECKSUM`. Restore with `RESTORE DATABASE` only on a lab instance, after `ALTER DATABASE ... SET SINGLE_USER WITH ROLLBACK IMMEDIATE`. Test the backup with `RESTORE VERIFYONLY`.

Do not put TCP 1433 on a public security group. From a laptop, use Systems Manager port forwarding to `127.0.0.1:1433` and point the connection string at that local port. The Developer Sandbox cannot join the VPC. Use the sandbox SQLite overlay, or run the API somewhere that can reach the private SQL address.

## Monitoring

`monitoring/cloudwatch-agent-windows.json` collects processor, memory, disk, and network counters plus System and Application warnings and errors. Install the CloudWatch agent on the instance and start it with that file. Terraform creates a 14 day log group and alarms for CPU and status checks when paid resources are enabled. The portal infrastructure page shows measured API, database, worker heartbeat, and optional HTTP probes. It uses NotConfigured or NotReported when a probe was not set. It does not invent CPU percentages.

## CI/CD

`.github/workflows/ci.yml` builds, tests, validates Terraform, builds the image, and runs Trivy. Image push to GHCR happens only on a push to main when the repository variable `ENABLE_IMAGE_PUBLISH` is `true`. OpenShift and Windows deploys are `workflow_dispatch` and expect secrets or a self-hosted Windows runner. They are not run on pull requests. No cloud credentials are stored in the repository.

`trivy.yaml` skips the development settings file and the browser demo, which contain the local demonstration password on purpose.

## Troubleshooting

The eight lab exercises, with symptoms, commands, cause, resolution, and verification, are in [runbooks/exercises.md](runbooks/exercises.md).

## Security

- Passwords are stored as PBKDF2-SHA256. Verification compares hashes in constant time and rejects extreme iteration counts.
- JWTs are HMAC-SHA256 and expire. The signing key comes from configuration.
- The portal cookie is HTTP-only. Production publish does not include `appsettings.Development.json`.
- Employees cannot read other people's tickets or internal notes.
- Login is rate limited.
- The API returns a generic message for unexpected errors and does not return password hashes.
- The Windows instance role is limited to Systems Manager core and the CloudWatch agent policy.
- SQL Server is not given a public ingress rule.
- OpenShift pods do not mount a service account token, drop capabilities, and run as non-root.

## Cost

The default Terraform apply creates no billed resources. Before setting `enable_paid_resources`, price the following in the AWS calculator for your region:

- One Windows Server 2022 EC2 instance. The lab default is `t3.large` with a 60 GB encrypted gp3 volume.
- A public IPv4 address, if the lab keeps `enable_public_ip` on.
- CloudWatch logs and alarms at low volume.
- An optional monthly budget notification.

Leave NAT gateways and three SSM interface endpoints off unless the instance is private and must still reach AWS APIs. Those are hourly charges. SQL Server Express, the OpenShift Developer Sandbox, and GitHub Pages do not require this Terraform stack. A managed OpenShift cluster on AWS is a separate and much larger cost and is not part of the apply.

Destroy lab resources with `terraform destroy` in `terraform/environments/lab` when the demonstration is finished. The GitHub Pages demo keeps working after the AWS resources are gone.

## Screenshots

These are from the local portal and the browser demonstration. They are not pictures of a live AWS account.

![Ticket SD-1060 with a comment and history](docs/screenshots/portal-ticket.png)

![Ticket search for dock, one matching row](docs/screenshots/portal-tickets.png)

![Simulated infrastructure page with an IIS failure and recovery steps](docs/screenshots/demo-health.png)

## Resume summary

Built a .NET 10 ITSM portal, OpenShift API, and Windows worker with role-based ticket workflow, EF Core persistence, and measured health checks. Automated Windows IIS and SQL Express setup, OpenShift manifests that satisfy restricted pod security, and Terraform for a cost-gated Windows Server 2022 lab on AWS. Added GitHub Actions for build, test, Terraform validation, and Trivy scanning, plus a GitHub Pages demonstration that runs without the cloud environment.

## What was verified here

`docs/verification.md` is the current status: what passed, what still has to be fixed, and the next steps.

Checked on this workstation: `dotnet test`, Terraform validate for both environments, and the portal and browser demonstration. GitHub Actions on `main` then passed build, test, Terraform, Trivy, and the image build. The static demonstration is published at https://alex-rahi.github.io/ServiceDesk/.

AWS, OpenShift, IIS, SQL Server Express, and the Windows Service heartbeat still need a host or an approved apply. Those deployments are not described as successful.
