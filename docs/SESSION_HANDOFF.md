# Session handoff

## Current state

CI/CD implementation prepared on 2026-12-19. Repository HEAD remains `8497e93` (`Initial commit`); branch is `main` tracking `origin/main`. The worktree contains the prior audit docs and `AGENTS.md` as untracked files, plus the CI/CD changes described below. Nothing has been committed, pushed, or deployed.

## Completed work

- Read `AGENTS.md` and this handoff before implementation; preserved the constitution and adopted its production safety rules.
- Consolidated the existing workflow into `.github/workflows/ci.yml`. CI performs locked restore, Release build/publish, Liara config validation, Docker build, and browser plus burst tests against the Docker container and isolated PostgreSQL.
- Refined `.github/workflows/liara.yml`: manual `workflow_dispatch`, branch guard for `main`, shared CI validation, non-cancelling production concurrency, Liara CLI 9 deployment with `LIARA_API_TOKEN`, and an HTTP/body health check.
- Corrected `liara.json` to the current Liara CLI schema and set Germany build location, Docker platform, existing app name, and port 8080.
- Hardened Git/Docker ignore rules; pinned Playwright and Requests in `tests/requirements-ci.txt`; updated README and operational/decision/roadmap/handoff docs.
- Investigated the Kerberos warning: no Kerberos/GSSAPI package/configuration or warning was found locally. No runtime change made.
- No application behavior, production environment, or Git history was changed.

## Files changed

- Modified: `.dockerignore`, `.gitignore`, `.github/workflows/liara.yml`, `README.md`, `liara.json`, `docs/DEPLOYMENT.md`, `docs/OPERATIONS.md`, `docs/DECISIONS.md`, `docs/ROADMAP.md`, `docs/SESSION_HANDOFF.md`, `CHANGELOG.md`.
- Replaced `.github/workflows/check.yml` with `.github/workflows/ci.yml` while retaining and extending the existing checks.
- Added `tests/requirements-ci.txt`.
- Previously created untracked files remain: `AGENTS.md`, `CHANGELOG.md`, and the persistent `docs/` set. Review them for inclusion in the next commit; none were staged.
- Existing `VERIFIED.md` and `STAFF-FA.md` were preserved.

## Decisions and findings

- Existing README remains the detailed first-deployment and product-operations guide; new deployment docs link to it to avoid losing/repeating its value.
- Highest-priority follow-up: validate Liara TLS/forwarding behavior and rehearse isolated restore; agree student-data retention; define safe migration procedure for multiple replicas.
- Other debt: missing relational constraints, per-process throttling, in-memory unbounded reporting, limited observability, no MFA/recovery UI, mutable/unpinned CI dependencies, and tests not exercising the built container.
- Liara CLI 9 reference supports the requested deploy flags. The JSON schema defines root `platform`, `port`, and `build.dockerfile/location`; existing `docker.timezone` was not schema-backed. `Clock.Tehran` handles app timezone explicitly.
- Workflow is manual-only; its deployment job skips non-`main` refs. It does not declare or update production environment variables. GitHub `production` environment secret/reviewer setup remains an operator step.
- Persian strings in existing source and documentation appear as mojibake in the checked-in text. Treat this as an encoding investigation; do not bulk-convert without verifying raw bytes and intended text. The one-commit history provides no earlier version to recover from.
- Git history has a single initial commit, so historical evolution cannot be inferred.

## Verification

- `dotnet restore School.csproj --locked-mode`: succeeded with warning `NU1900` because NuGet vulnerability metadata at `api.nuget.org` was unreachable.
- `dotnet build School.csproj -c Release --no-restore`: succeeded, 0 errors, 1 `NU1900` warning.
- `dotnet publish School.csproj -c Release --no-build -o .artifacts/publish`: succeeded.
- Docker CLI exists, but `docker build` could not connect because the Docker Desktop Linux engine pipe is unavailable. The local browser/DB integration test was therefore not run; there is no .NET test project. The CI workflow now runs the available Playwright browser/burst suite against the image.
- `liara.json` parsed as JSON. No actual Liara CLI invocation or live health request was made.
- No production connection, push, merge, or deployment was performed.
- Persian content was not converted. Existing bytes/source display mojibake in this workspace; no safe canonical source was identified.

## Pending approvals

- No push or deployment has been requested or performed. Await the owner's approval before pushing/merging or running the manual production workflow.

## Next actions

1. Review and approve the proposed worktree, then include the appropriate existing untracked documentation and `AGENTS.md` in a deliberate commit.
2. Before pushing, run CI in GitHub; local Docker validation was blocked by the unavailable daemon.
3. Configure GitHub `production` environment, add `LIARA_API_TOKEN` as a secret, and optionally require reviewers.
4. Before first deploy, create and rehearse an isolated database restore, verify existing Liara runtime variables, and review startup migration/backward compatibility.
5. Dispatch the Liara workflow from `main` only after explicit deployment approval; verify health and application flows afterward.
6. Follow the remaining product/security work in `ROADMAP.md`.
