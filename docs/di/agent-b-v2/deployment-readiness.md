# MOMAP Agent B deployment readiness report

## Status

**PARTIAL — ready for staging preparation, not production deployment.**

- Implementation commit: `df71ae5105cb139de4053447971bdee598811a66`

## Completed

- CI trigger updated for `integration/momap-2-reconciled` on pull request and push.
- EF migration upgrade and clean migration rehearsals passed.
- Identity, MFA/TOTP, recovery code, session revocation, CSRF, organization isolation and source operations implemented.
- Recovery-code replay focused integration test passed.
- Public and admin Angular runtime API configuration prepared through `window.MOMAP_CONFIG.apiBaseUrl`.
- SPA deep-link redirects and deployment security headers prepared for Pages.
- API CORS, secure cookie, forwarded-header, HTTPS/HSTS and persistent Data Protection configuration prepared.
- API live and ready health endpoints implemented.
- Full provider-neutral Docker Compose and migration runner configuration prepared.
- API, migration, worker, public and admin Dockerfiles built successfully.
- API live and ready endpoints passed against disposable PostGIS in host-runtime smoke.
- Public `/explore` and admin `/login` deep links passed browser smoke.
- Docker daemon and pinned PostGIS image verified.

## Verification

| Check | Result |
|---|---|
| .NET build | PASS, zero warnings/errors |
| Unit tests | PASS, 54/54 |
| Integration tests | PASS, 38/38 before recovery test; recovery test PASS separately |
| Contract tests | PASS, 8/8 |
| Public Angular tests/build/audit | PASS, 38 tests, zero advisories |
| Admin Angular build/browser/audit | PASS, one smoke, zero advisories |
| EF model drift | PASS |
| EF clean migration rehearsal | PASS |
| EF previous-to-Identity migration upgrade | PASS |
| API live/ready host smoke | PASS |
| Public/admin browser deep links | PASS |
| Docker API/migration/worker/public/admin builds | PASS |
| Docker Compose v2 | BLOCKED; plugin unavailable in environment |
| Supabase owner database | NOT_RUN, no credentials or authorization |
| Production deployment | NOT_RUN |

## CI

PR #26 targets `integration/momap-2-reconciled`. The workflow now includes that branch for pull request and push triggers. The existing workflow retains locked restore, build, format, advisory, test, both Angular builds/audits, Chromium and PostGIS smoke jobs. EF migration model and update verification is added.

GitHub-hosted CI status remains a separate hosted evidence item. The Cloudflare Pages admin and public checks are Cloudflare status, not GitHub quality gates.

## Runtime configuration

Set the API origin without placing credentials in Angular:

```javascript
window.MOMAP_CONFIG = {
  apiBaseUrl: "https://api.example.invalid"
};
```

Required API variables:

- `ConnectionStrings__Momap`
- `MOMAP_ALLOWED_ORIGINS`
- `MOMAP_AUTH_COOKIE_SAMESITE`
- `MOMAP_DATA_PROTECTION_PATH`
- `MOMAP_TRUST_FORWARDED_HEADERS`
- `MOMAP_HTTPS_REDIRECTION`

Cross-origin Pages deployments require exact HTTPS CORS origins and cookie `SameSite=None; Secure`. Same-origin reverse-proxy deployments may use `Strict` or `Lax`. Cloudflare Access does not replace server-side Identity/MFA/RBAC.

## Supabase and database

No owner Supabase database was accessed or migrated. Runtime and migration credentials must be separated. Use SSL and verified connection pooling/direct-connection modes. Production migration requires backup, restore rehearsal, privileged migration access and a forward-fix rollback plan.

## Unresolved risks

- Compose v2 unavailable in this environment; direct Docker image builds passed but full orchestrated stack runtime remains blocked.
- Live Cloudflare Pages API routing has not been configured against a deployed API.
- Supabase credentials and provider network mode are unavailable.
- Public live event/sidebar and live map tile verification remain unverified.
- Agent A cross-review of acquisition, AI, moderation and national jobs is pending.
- Partner/community, monetization and national partition functionality remain outside current implementation boundary.

## Exact owner next actions

1. Approve and provide an independently hosted API origin.
2. Configure exact API base runtime values in the existing Pages applications.
3. Confirm Cloudflare Access and API callback/cookie topology.
4. Supply separate Supabase runtime/migration credentials through a secret store.
5. Rehearse migration and backup/restore on a non-production Supabase project.
6. Approve production deploy and live source activation.
