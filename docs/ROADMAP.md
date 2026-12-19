# Engineering roadmap

Priorities below are proposed from repository inspection, not commitments or estimates. Preserve existing behavior and Persian/RTL content in each implementation.

## P0: resolve before relying on production

1. **Validate the production edge/TLS contract.** Confirm forwarded headers and HTTPS scheme behavior with Liara, ensure `/health` is not an information leak concern, and test redirects/cookies from the real public hostname. Source currently trusts `TlsEdge` by rewriting scheme and does not configure forwarded-header middleware.
2. **Exercise recovery.** Run an isolated PostgreSQL restore and confirm the paired image/schema rollback procedure, including Data Protection certificate recovery. README requires this operationally; no automation/evidence is in this repo.
3. **Agree retention and access policy.** Student-identifying data and answers have no purge job. Document an approved retention period and limit access to exports/backups.
4. **Review startup migration behavior.** Migrations run at app startup. Establish a controlled single migration runner or release procedure before increasing replicas, and rehearse migrations against a copy.
5. **Confirm the Kerberos warning source if it recurs.** No Kerberos/GSSAPI package or warning was found in the repository or local build. Obtain the exact Liara log excerpt and inspect PostgreSQL auth configuration before changing runtime dependencies.

## P1: security and reliability

1. **Audit Persian text encoding.** Several existing source/UI/document strings display as mojibake (for example `Ø²Ù...`) in the checked-in text as read in this workspace. Verify raw bytes and intended rendering in a Persian-capable editor/browser before attempting repair; available Git history has only the same initial commit, so do not bulk-rewrite without a trustworthy source.
2. **Add relational integrity.** Review and migrate missing Contest/Seat/Grant foreign keys and delete behaviors; inspect existing data first. Current indexes provide uniqueness but do not enforce all ownership references.
3. **Improve security posture for staff accounts.** Assess MFA, recovery, password policy, session revocation, and owner recovery; currently Identity password length and lockout are configured, but no MFA/recovery UI is present.
4. **Make rate limits deployment-aware.** Current login/admission limits are per-process. Decide on edge/shared enforcement and document proxy IP handling before multiple replicas.
5. **Expand operational observability.** Separate liveness/readiness semantics, add structured non-sensitive diagnostics/alerts for startup failures, migration issues, database saturation, and elevated errors.
6. **Protect and bound reporting.** Add pagination/streaming or explicit limits for reports and CSV exports; validate with representative data volumes.

## P2: CI/CD and maintainability

1. **Pin GitHub Actions to immutable commit SHAs.** The current workflows use action major tags. Keep updates deliberate and reviewable.
2. **Add stronger supply-chain checks.** Consider dependency and container vulnerability scanning, and pin the .NET base images by digest with a documented update process.
3. **Strengthen regression coverage.** Add isolated automated tests for antiforgery, input limits, schedule edges, migration upgrade/rollback compatibility, and more authorization cases. The new CI runs current browser and burst checks against the Docker artifact.
4. **Add staged release governance.** Introduce staging, immutable image tags/digests, migration review, approval-gated promotion, and post-deploy health checks. Current deploy is manual-only but rebuilds source on Liara.
5. **Reduce controller coupling.** Extract contest/run workflows into focused services only when tests or upcoming features justify it; retain current public routes and serialized data compatibility.
6. **Version serialized payloads.** Add an explicit schema version and compatibility tests for contest snapshots and run plans before format changes.

## Suggested sequence

Start with production edge and restore rehearsals, then retention decisions and migration controls. Implement CI artifact testing and pinned dependencies next. Address relational constraints and report scaling in reviewed, backward-compatible migrations. Defer service extraction until a concrete change makes the current controller boundaries a bottleneck.
