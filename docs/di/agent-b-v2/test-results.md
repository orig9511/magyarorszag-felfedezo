# Agent B v2 test results

All dates and results reflect the isolated branch work in this session.

## Passed

- SDK: 10.0.405, restore/build, zero warnings and errors.
- Unit tests: 54/54.
- Integration tests: 38/38 against disposable loopback PostGIS database `momap_test_v2_identity`.
- Contract tests: 8/8.
- EF migration model: no pending model changes.
- EF migrations: additive Identity/session migration generated and applied in integration fixture.
- Public Angular: 38/38, production build, zero npm advisories.
- Standalone admin: fixture browser smoke passed at desktop/mobile paths, production build, zero npm advisories.
- PostGIS: container verified with PostGIS 3.4.3.
- .NET dependency advisory scan: no vulnerable packages reported.
- .NET formatting: pass.
- Recovery replay: pass; reuse is rejected or throttled.
- Docker API, migration, worker, public and admin builds: pass.
- API live/ready host smoke: pass against disposable PostGIS.
- Public `/explore` and admin `/login` browser deep-link smoke: pass.

## Security behavior passed

- Anonymous `/api/admin/session` denied.
- Anonymous legacy `/api/v1/admin/*` routes remain absent.
- Antiforgery endpoint available.
- Login without an antiforgery token rejected.
- Cross-organization access denied for missing membership.
- Cross-organization access allowed for active owner membership.
- MFA TOTP login verified.
- Session revocation invalidates the current session.
- Per-session MFA assurance is enforced by the MFA authorization policy.
- Recovery codes are generated during MFA enablement.
- Source approval rejects incomplete policy.
- Approved source policy can be enabled; audit behavior is exercised.

## Blocked or not run

- Hosted GitHub Actions status on the feature branch: not yet verified.
- Agent A candidate cross-review not run in this turn.
- Full application Docker/API/worker smoke not run.
- Production deployment, live sources and paid providers not run.
- National scan and partner monetization not run.
