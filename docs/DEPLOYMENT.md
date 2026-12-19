# Deployment

## Current deployment shape

`Dockerfile` is already source-buildable and multi-stage: it restores the locked .NET 10 dependencies, publishes into the ASP.NET runtime image, runs as non-root `$APP_UID`, and listens on 8080. No application runtime change was needed.

`liara.json` follows the Liara CLI schema: existing app `schoolcontest`, Docker platform, port 8080, root Dockerfile, and Germany build location. The previous `docker.timezone` object was not in the published schema; the app already converts timestamps explicitly to Tehran time in `Clock.Tehran`.

`.github/workflows/ci.yml` runs on pushes and pull requests, restores locked dependencies, builds and publishes, then runs the browser and burst regression checks against the image built in that job. It also checks the target app/platform/port/build location and rejects non-empty `liara.json` `envs`. `.github/workflows/liara.yml` is `workflow_dispatch` only and calls the same CI workflow before deploying. Deployment is skipped unless the selected ref is `main`, uses a non-cancelling production concurrency group, and checks `/health` afterward. It does not declare or update production environment variables.

Liara CLI 9 publishes `--app`, `--port`, `--api-token`, and `--no-app-logs` for `liara deploy`; its schema supports root `platform`, `port`, and `build.dockerfile/location`. See the [CLI deploy reference](https://www.npmjs.com/package/@liara/cli) and [Liara CLI JSON schema](https://github.com/liara-cloud/cli/blob/master/schemas/json/liara.json). The workflow uses the owner-specified `npm i -g @liara/cli@9` and command options.

## Production setup

Follow the existing, detailed procedure in [`README.md`](../README.md), especially its Liara runtime variable table, TLS edge requirements, PFX/Data Protection guidance, bootstrap Owner procedure, rehearsal, backup/restore, and rollback steps. That file remains the operational source for exact first-deployment steps.

Never commit credentials, expose PostgreSQL publicly, point tests at production, or deploy without explicit approval. Preserve the existing Liara app and database. Verify TLS forwarding assumptions before setting `TlsEdge=true`; the app trusts that setting and rewrites request scheme.

## Release checklist

1. Review the full Git status, including untracked `AGENTS.md` and audit documentation; preserve them and decide deliberately which should enter the next commit.
2. Confirm CI passed for the exact `main` commit to be released. The Liara workflow repeats CI before deployment.
3. Check Liara still has the intended app `schoolcontest`, Docker platform, existing PostgreSQL connection, and required runtime variables. The workflow sends no environment-variable update. Keep secret values out of logs and documentation.
4. Review migrations and startup behavior. `Program.cs` runs `Database.MigrateAsync()` during application startup. A new schema change must be backward-compatible with both current and rollback app versions; test against an isolated production-like database first. This assignment adds no migration.
5. Create a fresh production database backup and confirm a restore can be performed to an isolated database. Preserve the existing app and database.
6. Configure the `LIARA_API_TOKEN` GitHub secret (preferably on the `production` environment), then manually run `Deploy SchoolContest to Liara` from `main`. Configure required reviewers on the GitHub `production` environment if a second approval before the deploy job is desired.
7. Wait for the workflow’s health check to receive HTTP success and exact response `ready`; then perform a staff sign-in and a small rehearsal without using real student data.

## GitHub setup and first deployment

1. Commit and push the reviewed repository files through the normal approved Git process; do not include local secrets, database dumps, or build output. In particular, review the currently untracked `AGENTS.md` and persistent docs rather than assuming they are already on GitHub.
2. In GitHub repository **Settings → Environments**, create `production`. Add a required reviewer if the account supports it and the school wants approval inside the workflow. Deployment concurrency is already enforced in YAML.
3. Add repository or `production` environment secret named exactly `LIARA_API_TOKEN`. Do not add the token as a variable or commit it. The deployment job receives it only as `LIARA_TOKEN` in its process environment.
4. Protect `main` with pull requests and require the `SchoolContest CI / verify` check before merging. CI itself does not deploy.
5. Confirm the pre-existing Liara app and PostgreSQL database are healthy, back up PostgreSQL, and verify all current runtime variables remain configured. Do not recreate the app/database or change those values for this workflow.
6. In **Actions → Deploy SchoolContest to Liara → Run workflow**, select `main` and dispatch. A workflow run selected from any other ref validates but skips deployment.
7. Confirm validation and deployment both succeed. Verify `https://schoolcontest.liara.run/health` returns `ready`, sign in to staff, and run a test contest. The workflow has no automatic push/deploy trigger.

The pipeline intentionally does not build a release artifact in GitHub and then send it to Liara; Liara builds the source using the checked-in Dockerfile. CI independently builds and tests that same Docker context first. The exact deployed Docker image is rebuilt remotely, so base-image drift between CI and Liara remains possible until images are promoted by digest.

## Kerberos warning investigation

No Kerberos/GSSAPI package or configuration is explicitly referenced in the project or lock file, and the local restore/build did not emit a Kerberos warning. The only local restore warning was `NU1900` because NuGet vulnerability metadata at `api.nuget.org` could not be reached in this environment. No runtime or authentication change was made. If Liara emits a Kerberos warning at runtime, capture its exact non-secret log line and check the active PostgreSQL authentication method before deciding whether it is an optional-driver notice or a connection issue; production logs were not available during this assignment.
