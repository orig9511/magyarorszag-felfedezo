# Phase 01 — Known issues and limitations

## SEC-001 — BLOCKING — Inherited frontend dependency advisories

- **Status:** OPEN / INHERITED; no Phase 01 dependency changes.
- **Evidence:** `npm audit --workspace=apps/frontend` exits 1 with 87 findings: 6 critical, 28 high, 49 moderate and 4 low. The direct `maplibre-gl@4.7.1` dependency and Angular 17 dependency tree are among the affected packages.
- **Impact:** Security/no-regression gate cannot be marked PASS until the affected paths and supported remediation are reviewed.
- **Disposition:** Not fixed here. Preserve frontend behavior; do not hide the findings or perform an unreviewed major dependency upgrade. Review advisories and approve targeted updates in a dedicated change.

## OPS-001 — BLOCKED — Docker Compose runtime unavailable

- **Status:** BLOCKED by environment.
- **Evidence:** `docker compose version` returns `docker: unknown command: docker compose`.
- **Impact:** `compose.yaml` was syntax-reviewed, but `docker compose up` and its healthcheck were not exercised. An isolated PostGIS container was tested directly and responded successfully.
- **Disposition:** Re-run the Compose smoke when the CLI/plugin is available.

## API-001 — Known foundation limitation — Readiness does not probe the database

- **Status:** OPEN; deferred to the database phase.
- **Evidence:** `/health/ready` reports application readiness. The current Phase 01 API does not perform database queries or migrations, and the connection is optional.
- **Impact:** A 200 response does not establish database availability. Do not treat this endpoint as a database-integrity or migration check.
- **Disposition:** Add dependency-aware readiness with database integration tests when database connectivity becomes an implemented API dependency.

## BUILD-001 — Existing Angular build warnings

- **Status:** OPEN / INHERITED.
- **Evidence:** Production build succeeds but reports unused TypeScript files and CommonJS optimization bailouts for `maplibre-gl` and `qrcode`.
- **Impact:** Build is successful; optimization and compiler warnings remain.
- **Disposition:** No unrelated frontend cleanup in Phase 01.

## PDF-001 — PDF reports unavailable in current environment

- **Status:** BLOCKED by missing tools.
- **Evidence:** `pandoc`, LibreOffice, Chromium and `wkhtmltopdf` are unavailable.
- **Disposition:** Markdown and JSON are the persisted report formats for this phase.
