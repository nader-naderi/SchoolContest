# Operations

## Health and startup

`GET /health` calls `Database.CanConnectAsync()` and returns `ready` or 503. It proves database reachability at request time, not that migrations are current or that participant/staff flows work. Startup applies migrations and ensures Owner/Admin/Moderator roles; initial Owner creation requires `Bootstrap__User` and `Bootstrap__Password` only if no Owner exists.

The production workflow waits for the deployment command to finish and then retries the public health endpoint, requiring both a successful HTTP response and body `ready`. This is a deployment smoke check; it does not replace staff/student flow checks or database restore rehearsal.

## Data protection and backups

PostgreSQL contains Identity data, student run records, contest snapshots, audit records, and Data Protection keys. Configure a dedicated PFX and matching password through runtime secret configuration to encrypt persisted keys; keep recovery copies of the PFX and password independently of database backups. Losing or changing the key certificate can invalidate protected data/cookies.

Use managed, encrypted backups and rehearse restores into an isolated database before relying on them. Take a backup before schema upgrades. README documents a conservative rollback approach and notes there is no automated purge. Agree and document retention/deletion with the school; restrict exports and backup access.

### Pre-release backup and recovery

1. Before a production release, create a fresh backup using the configured Liara PostgreSQL backup facility. Record the backup identifier and release commit outside the application logs. Do not copy backup files into the repository or deployment context.
2. Rehearse restoring a recent backup to a separate, isolated database with no public access. Verify connection, migrations, an authorized staff sign-in in a controlled environment, and representative report data. Keep the existing production database untouched.
3. Back up the Data Protection PFX and its password independently and securely. A database restore without the matching key certificate may not preserve the ability to decrypt existing protected key material.
4. For a code-only failure with a backward-compatible schema, return to the last known-good Liara release or redeploy the reviewed prior source commit using an explicitly authorized release procedure.
5. If the schema changed incompatibly, stop new entries if practical, preserve a backup of the current production state, restore the pre-release database snapshot to a separate database, and use an explicitly approved connection change to pair the prior app version with that restored database. Never restore over production as an ad hoc rollback.
6. Reconcile submissions created after the backup before switching traffic. Verify `/health`, staff access, and run persistence after recovery.

The repository does not contain production backup credentials, an automated backup job, or a tested Liara release rollback command. Confirm the current console/plan's release recovery controls before the first workflow deployment; do not treat a green health check as proof of backup recovery.

## Logs and monitoring

The app records selected staff actions in the `Logs` table and displays the latest 100 in staff management. The audit found no checked-in centralized log/metrics exporter, alerting configuration, or documented incident playbook. Avoid adding names, answers, passwords, codes, or tokens to operational logs.

## Recovery and incident handling

For deployment rollback, follow the paired image/database recovery guidance in `README.md`; do not assume an older image can use a newer schema. Before restoration, stop new entries if practical, preserve a backup of the current state, restore to an isolated database, and reconcile post-backup submissions before switching. For suspected credential exposure, rotate the affected credential and review access; for student-data exposure, preserve evidence and follow the school's incident process.

## Known operational limits

- Health only verifies database connectivity.
- Rate limits are process-local.
- Results exports load all filtered runs in memory.
- A never-returning participant can remain incomplete; timeout is persisted on next contact.
- Disabling a staff account may take up to the configured one-minute security-stamp interval to invalidate an active cookie.
- No purge job, capacity baseline, backup restore automation, or staging deployment is present in the repository.
- The deployment workflow does not supply environment variables; preserve and verify the existing Liara runtime configuration before each release.
