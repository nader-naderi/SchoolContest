# Engineering decisions and constraints

This is a record of decisions visible in the current implementation and existing operational documentation. It does not imply a formal ADR process was previously used.

## Current decisions

| Decision | Rationale/evidence | Consequence |
|---|---|---|
| ASP.NET Core MVC monolith with EF Core/PostgreSQL | Project and source structure; one web project and one database | Simple deployment boundary; controllers currently contain multiple responsibilities |
| Published contests are immutable edition snapshots | `ManageController` copies draft JSON into `Edition`; runs store edition ID | Existing attempts remain tied to the published content version |
| Server-authoritative timing/scoring and PostgreSQL row locks | `PlayController.State` and join path; `README.md` | State transitions are serialized in database; process/network behavior still needs hosted load testing |
| Optional hashed bearer codes, otherwise browser-cookie seat identity | `PlayController.Join` | Codes improve repeat-entry control but do not prove a student's legal identity; cookie limits are resettable |
| Persist Data Protection keys in database, optionally certificate-protected | `Program.cs`, deployment README | Stable key material is required across restarts; certificate backup and rotation matter |
| CI validates a Docker image; production deployment is manually dispatched | `.github/workflows/ci.yml`, `.github/workflows/liara.yml` | Deploy requires main, completed CI, a GitHub secret, and production concurrency; no automatic deployment on push |
| Liara owns the source build for release | `liara.json`, `.github/workflows/liara.yml` | CI builds/tests the Docker source context, then Liara rebuilds it in Germany; base-image digest can differ between the two builds |
| CI shares one workflow between push/PR checks and manual deploy validation | `.github/workflows/ci.yml` `workflow_call` | The deploy path runs the same integration tests before using Liara CLI |

## Decisions requiring future review

- Whether schema/JSON evolution needs explicit version fields and compatibility readers.
- Whether to add missing relational constraints and corresponding migration/recovery plan.
- Whether operational rate limits should be edge-level or shared across replicas.
- Whether production deployment should gain staged image promotion and gated migrations.
- Whether CI should publish a digest-pinned image that Liara can deploy, removing the second source rebuild.
- Whether production secrets should be restricted to a GitHub `production` environment with required reviewers.
- Data retention duration and a safe deletion/export policy must be agreed with the school before implementing purge behavior.
