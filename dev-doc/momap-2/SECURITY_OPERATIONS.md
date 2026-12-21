# Security, privacy, infra and operating controls
## Authorization
Public read anonymous; internal admin and partner data server-side authenticated, authorization per role AND organization ID on every query. `system_admin`, `data_operator`, `moderator`, `partner_admin`, `partner_editor`, `viewer` with least privilege; MFA mandatory for admin, session revocation, short-lived access credentials, secure rotating refresh cookie, CSRF guard for cookie writes, login abuse throttling and audit. No static bearer operator token. Auth choice ASP.NET Core Identity or audited OIDC provider documented ADR Phase01/06.
## Secrets
Use env/secret manager; `.env.example` has placeholders only; local `.env` gitignored; never log DB connection string/ JWT key/provider secret, redact issue/PR screenshot. Supabase DB password remains only in user password manager and secret store. Database direct/session pooler choose based on IPv4 and client lifetime; migration privileged connection isolated from runtime least-privileged app role.
## Database privacy
EU region preferable; retention schedules raw imports 7–30 days provisional (check licence/privacy), audit 90 days or legal need provisional, no free-text PII in logs; public analytics aggregate only, consent lawful basis and transparent policy. GDPR cookies: essential first; optional ads/tracking opt-in, choice equal prominence, consent audit, withdrawal, mobile accessibility, no blocking map interactions.
## Legal sourcing
Source-by-source licence and robots assessment; attribution maintained through raw→normalized→public and tile provider; image licence explicit. Admin review cannot magically cure unauthorized reuse. Firecrawl account paid use needs separate explicit owner approval.
## Build/dependency
CI checks .NET restore/build/test/format, Angular lint/unit/build and Playwright, dependency advisories. Prior legacy 104 npm findings are not automatically new stack findings; analyze inherited frontend critical/high by reachability/exposure. Pin major versions and lockfiles, renovate/dependabot optional PR workflow.
## Backups
Supabase development DB backup policy verified to project plan; independent `pg_dump` encrypted export/restore drill outside Git; no raw customer data in repo. Git bundle from legacy still only local (as of Dec21 2026), do not delete legacy branches until durable external copy verified. Snapshot object store lifecycle, restore test and checksum. RPO/RTO targets provisional: dev RPO 24h / RTO 24h; production needs ADR.
## Monitoring
OpenTelemetry traces/metrics; Serilog structured; scrape runs counters, P95 latency, error rate, queue lag, quarantine backlog, source costs, daily snapshot age, DB connections, backups freshness. Minimal Grafana/Prometheus if manageable; cheaper log baseline first. Cost alert, log retention, exclude PII.
## Deployment
Local Docker Compose; Cloudflare Pages for Angular static sites; R2 via S3 adapter if enabled. API + always-on worker: fixed-cost VPS baseline comparison vs Cloudflare Containers; no Workers assumption of hosting an ordinary persistent .NET process. Cloudflare WAF cannot compensate insecure API.
