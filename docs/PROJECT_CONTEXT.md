# SchoolContest project context

## Product

SchoolContest is a Persian, right-to-left web app for running independent school competitions. Students enter a published contest, answer timed multiple-choice questions, and can resume a run using the browser cookie. Staff manage drafts, publish immutable editions, assign moderators, issue optional entry codes, review reports, and export results.

## Verified implementation

- ASP.NET Core MVC targeting .NET 10; EF Core with Npgsql and PostgreSQL.
- ASP.NET Core Identity roles: Owner, Admin, Moderator.
- Contest-specific draft JSON is copied into an `Edition` snapshot when published. Runs retain the edition ID, randomized plan, and answer history.
- Student names and optional class/school, attempts, scores, and answers are stored in PostgreSQL. Treat this as confidential student information.
- Local fonts and static assets are served by the app; the browser code is plain JavaScript. No external browser service is configured in the checked-in source.
- Docker listens on port 8080. Compose binds the development app to loopback port 5080.
- `GET /health` checks PostgreSQL reachability. Product URL and hosting configuration are described in `README.md`; no live production access was independently verified for this audit.

## Product and data boundaries

The app supports text-only questions, four distinct options, CSV import, up to 200 questions per contest, optional access codes, independently paced server-timed runs, and staff reporting. Browser-cookie identity can be reset by clearing cookies; codes are bearer credentials rather than verified legal identity. There is no automated retention or purge mechanism, as also disclosed in `README.md`.

Do not use real student information in development or CI. Any production use should have an agreed retention/deletion date, restricted staff access, protected backups, and rehearsed recovery.

## Source of truth

Implementation facts in this document were checked against `Program.cs`, `Models.cs`, `PlayController.cs`, `ManageController.cs`, `School.csproj`, `Dockerfile`, `compose.yaml`, `liara.json`, migrations, tests, and `README.md` at the audit commit. Git currently has one commit (`8497e93`, “Initial commit”); `AGENTS.md` is present in the workspace but untracked. Its engineering rules are adopted for future SchoolContest work and it must not be silently replaced or weakened.
