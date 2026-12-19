# Architecture

## Runtime shape

```text
Student/staff browser
  -> ASP.NET Core MVC endpoints and Razor views
  -> PlayController / ManageController
  -> SchoolDb (EF Core, PostgreSQL)
       Identity users/roles, contests, editions, seats, runs, audit logs,
       moderator grants, Data Protection keys
```

The app is a compact MVC monolith. `Program.cs` configures Identity, PostgreSQL, Data Protection, antiforgery, rate limits, response security headers, HTTPS edge handling, startup migrations, and the initial Owner bootstrap. `PlayController` owns participant flows; `ManageController` owns staff flows and authorization. `Models.cs` contains persistence entities and contest rules. Razor views render the Persian RTL interface; `wwwroot/site.js` drives quiz interaction.

## Data and contest lifecycle

- `Contest.Draft` holds editable serialized rules/questions. `Revision` rejects stale edits.
- Publishing writes an `Edition.Snapshot`, points `Contest.Live` to it, and opens the contest. Existing runs use their stored edition, plan, and answers.
- `Seat` stores a per-contest hashed browser/code key and attempt counters. Unique indexes constrain seat keys and seat attempt numbers.
- A `Run` has a random GUID, student-provided identifying fields, edition reference, question/order plan, answer history, score, timestamps, and void marker. Row locks serialize run state changes and seat admission.
- `Grant` associates moderators with contests. Staff route-level roles and contest-specific `Allowed()` filtering govern management access; sensitive actions such as publishing, codes, reset, and export require Admin or Owner.

## Security controls observed

- MVC automatically validates antiforgery tokens for unsafe methods; cookies are HTTP-only and SameSite=Lax. Production auth cookies require Secure.
- Password minimum length is 12; Identity lockout is enabled by failed sign-in; staff login and participant admission have fixed-window rate limits.
- Data Protection keys persist in PostgreSQL and can be wrapped with a configured PFX certificate.
- Security headers include CSP, `nosniff`, no-referrer, no-store, and production HSTS. Production rejects non-HTTPS requests except `/health`, with an optional trusted-edge scheme override.
- SQL values in raw SQL paths use EF interpolated SQL. Access codes are generated randomly and stored as SHA-256 hashes.

These are code observations, not an independent security assessment. See `ROADMAP.md` for areas needing follow-up.

## Architectural constraints and debt

- Controllers combine HTTP handling, validation, persistence, transaction management, and business rules. This is straightforward at current size but makes isolated testing and future change harder.
- Rules, edition snapshots, run plans, and answer history are serialized JSON text without explicit schema/version metadata. Changes to JSON shape need compatibility planning.
- No explicit FK from `Edition` to `Contest`, `Grant` to Identity user/Contest, `Seat` to Contest, or `Run` to Contest is configured; only Run-to-Edition and Run-to-Seat relationships are configured. Referential integrity is therefore incomplete.
- Report queries materialize all matching runs before rendering/exporting. Large events can increase memory and response time.
- Rate limiting uses in-process fixed-window limiters; limits multiply across replicas and reset on process restart.
- Startup performs EF migrations and owner bootstrap in the web process. Multiple simultaneous replicas starting against an unmigrated database need operational scrutiny.

## Key files

| Area | Files |
|---|---|
| Startup and middleware | `Program.cs` |
| Entity model and rules | `Models.cs` |
| Student flow | `PlayController.cs`, `Views/Play/`, `wwwroot/site.js` |
| Staff flow | `ManageController.cs`, `Views/Manage/` |
| Schema | `Migrations/` |
| Container and local stack | `Dockerfile`, `compose.yaml`, `liara.json` |
| Automated checks | `.github/workflows/check.yml`, `tests/` |
