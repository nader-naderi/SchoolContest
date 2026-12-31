# زنگ مسابقه | School Contest

## Engineering portfolio overview

A Persian-first examination/competition platform. **Engineering value:** compact MVC architecture, immutable published contest editions, timed/admission workflows, per-contest authorization, transactional persistence and concurrent admission regression checks. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains the student/staff request paths, data lifecycle and security controls. [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) records deployment boundaries; [.github/workflows/ci.yml](.github/workflows/ci.yml) defines isolated PostgreSQL, container and browser checks.

The repository is source evidence, not a guarantee of current production availability, security certification or live test status. Run verification against an isolated development database only. The existing operational instructions below remain intact; no code, workflows, deployed service or data changed in this README review.


One Persian RTL school, multiple independent competitions. ASP.NET Core MVC 10, EF Core, PostgreSQL, Identity, local Vazirmatn and plain JavaScript. No third-party browser services. The announcement URL is /c/your-slug. Staff enter at /Manage/Login. GET /health checks database reachability.

## First deployment on Liara

1. Use a private GitHub repository. Extract the source archive, and put Dockerfile, liara.json, School.csproj, Views and the other files directly at the repository root. Keep dotfiles. From that directory, for a new empty repository only, run the following after substituting your own remote.

```bash
git init -b main
git add .
git commit -m "Initial school competition release"
git remote add origin https://github.com/YOUR_ACCOUNT/YOUR_REPOSITORY.git
git push -u origin main
```

2. In [Liara](https://console.liara.ir/) provision a PostgreSQL database and a Docker application in Iran on the same private network. Confirm the region of the database, backups and app. Keep PostgreSQL private. Use a dedicated database and a role allowed to create and modify tables there. Start with one always-on app replica. Use port 8080. Deploy this existing app through the manual GitHub Actions procedure in [DEPLOYMENT.md](docs/DEPLOYMENT.md); do not also enable an independent Liara GitHub auto-deploy trigger. Set the Docker platform and Germany build location. The source build requires access to the Microsoft runtime base image and NuGet. Preserve the existing application and database when applying this procedure.
3. Enable HTTPS and force all public HTTP to HTTPS at the edge before sign-in. Do not expose port 8080 publicly. Set these **runtime environment variables** in Liara before the first deployment. Never commit real values or paste them in chat.

| Variable | Value |
|---|---|
| ConnectionStrings__School | Host=PRIVATE_HOST;Port=5432;Database=DATABASE;Username=USER;Password=SECRET;Maximum Pool Size=30;Timeout=10 |
| Bootstrap__User | A new ASCII username such as schoolowner |
| Bootstrap__Password | Unique password, preferably 20+ characters including uppercase, lowercase, a digit and punctuation |
| TlsEdge | true only behind an HTTPS-only reverse proxy. The app trusts this setting and treats internal requests as HTTPS |
| ASPNETCORE_ENVIRONMENT | Production |
| KeyCertificate | Recommended before first use. Base64 of a dedicated password-protected RSA PFX, generated below |
| KeyPassword | Password used for that PFX |

Use the actual host, database name, port and credentials from the database panel. Use Npgsql key/value syntax, not a postgres:// URL. Quote connection string values containing semicolons. Use verified TLS for the database when available, with the appropriate CA and matching hostname. Keep pool size below your plan’s connection limit with headroom for administration. Confirm the TLS redirect works for every public domain. The app rejects plain HTTP except /health when TlsEdge is off in production.

Generate the key encryption certificate in a private folder outside the repo. OpenSSL prompts for passwords. On Windows PowerShell use the last command to read the Base64 value instead of openssl base64 if preferred.

```bash
openssl req -x509 -newkey rsa:3072 -days 1825 -subj "/CN=School-Keys" -keyout school.key -out school.pem
openssl pkcs12 -export -out school.pfx -inkey school.key -in school.pem
openssl base64 -A -in school.pfx
```

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path .\school.pfx)))
```

Back up the PFX and password independently of the database. The application stores Data Protection keys in PostgreSQL. Omitting the certificate leaves those keys unencrypted in the database. Preserve the same certificate across deploys. Changing it without a rotation plan can invalidate sessions.

4. Deploy. The app applies included EF migrations and creates the first Owner only when no owner exists. Check /health for "ready", then sign in at /Manage/Login. Remove both Bootstrap variables after confirming access and redeploy. Changing Bootstrap variables does not reset an existing password. Keep the owner credential in a password manager.
5. Create a separate rehearsal contest, import wwwroot/sample.csv, publish, and open the link in a private mobile browser. Check a wrong answer, timeout, refresh, result export and an app restart. Test on school Wi-Fi and mobile data. Check that staff and students can still use the site after redeploy. Use a new slug for the actual event. Never use real student information in development, CI or GitHub.
6. Before opening registration, enable managed backups and verify a restore to an isolated database. Take another backup before each upgrade and export private results after closing. For rollback, close entry, restore the previous image if schema-compatible or restore the paired database snapshot to a separate database and point the old build to it. Reconcile newer answers before switching. Keep backups encrypted within Iran. Agree on a deletion date with the school. There is no automated data purge.

Reference: [Liara Docker deployment and GitHub configuration](https://docs.liara.ir/paas/docker/how-tos/deploy-app/).

## Local development

With Docker Compose, set DB_PASSWORD to a long random alphanumeric value and OWNER_PASSWORD to a unique complex password in your shell. Run `docker compose up --build`. Open http://127.0.0.1:5080/Manage/Login as owner. Compose uses Development and is for loopback only. Data persists in the pg volume.

Alternatively, install .NET 10 SDK and PostgreSQL. Set ConnectionStrings__School, Bootstrap__User and Bootstrap__Password in your process environment. Set ASPNETCORE_ENVIRONMENT=Development locally. Run `dotnet restore --locked-mode` and `dotnet run --urls http://127.0.0.1:5080`. Use `dotnet ef migrations add Name -- --design` with dotnet-ef 10 and a disposable configured database for schema changes. The solution opens directly from School.csproj.

## Verification

Run the following only against an isolated, disposable instance. The tests create accounts and contests. Set the same Bootstrap__User and Bootstrap__Password in the test shell. TEST_URL defaults to http://127.0.0.1:5080. Optionally set CHROMIUM to a known Chromium binary. Set BURST=30 to include the concurrent two-question flow.

```bash
python -m pip install playwright requests
python -m playwright install chromium
python tests/browser.py
```

The GitHub CI workflow performs a locked restore, Release build and publish, builds the Docker image, then runs the browser regression and optional burst flow against that image and an isolated PostgreSQL service. It does not deploy. The separate Liara workflow is manual-only and restricted to `main`; see [deployment instructions](docs/DEPLOYMENT.md). Rehearse your own peak on staging, including the real question count and phone networks. The global admission limiter allows 100 joins per second per process. Login allows 40 attempts per minute per process. Tune these limits with measurements before a mass start.

## Design and operational boundaries

- Staff roles are Owner, Admin and Moderator. Owners create admins. Admins create and assign moderators. Moderators can edit assigned drafts and see assigned student reports. Only admins and owners can publish, change access, export, generate codes and void a run. Disabling an account can take up to one minute to revoke its active cookie.
- Publish makes a frozen JSON snapshot. Each run stores the version ID, its own question and option order and a JSON answer history. PostgreSQL row locks serialize starts per seat and updates per run. A unique seat and attempt number constrain duplicates. Keep version filters on when scoring rules differ. CSV choice numbers refer to original option order.
- Registration windows apply to new starts in Tehran local time. Closing entry does not end existing runs. Students proceed independently. Time starts when the server starts the question. No grace period or offline scoring. A timeout is recorded on the next contact. A never-returning student may remain incomplete. The feedback screen can pause between questions. Immediate answers can be shared, so consider randomization.
- Without codes the limit is tied to a browser cookie. Clearing cookies bypasses it. Use private school-issued codes for ranked events. Codes are bearer credentials, not verified legal identity. Only hashes are stored. Download them once and distribute privately. Lost sessions require staff to void the affected attempt for a replacement. A void preserves audit history. Shared devices should use a fresh private session per student.
- Question bank is per contest, text only, four distinct options, 200 questions maximum. CSV uses UTF-8 comma delimiters, English digits, optional seconds and explanation, exact sample header. For Excel use Save As CSV UTF-8. No XLSX parser. Keep text fields quoted when they contain commas. Preview before adding. Avoid duplicate imports.
- Reports load all matching runs in memory. Filter by version and class for larger events. No live synchronized game, public ranking, arbitrary HTML, custom image upload, SMS, multi-school tenancy or external analytics. This release has no standalone password recovery or self-service student data deletion. Retain owner access.

## Engineering documentation

- [Project context](docs/PROJECT_CONTEXT.md) and [architecture](docs/ARCHITECTURE.md)
- [Deployment](docs/DEPLOYMENT.md) and [operations/recovery](docs/OPERATIONS.md)
- [Engineering decisions](docs/DECISIONS.md), [roadmap](docs/ROADMAP.md), and [session handoff](docs/SESSION_HANDOFF.md)
- [Changelog](CHANGELOG.md)
