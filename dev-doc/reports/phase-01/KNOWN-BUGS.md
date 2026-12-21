# Phase 01 — Known issues and limitations

## SEC-001 — BLOCKING — Frontend build-tool dependency advisories

- **Status:** OPEN / BLOCKING; no high or critical risk accepted.
- **Evidence:** `scripts/audit-frontend-dependencies.cjs` traverses only the `apps/frontend` package-lock graph and fails on all high/critical findings. It currently reports:
  - `cross-spawn@7.0.6`, critical, at `@angular/cli@21.2.34 → @modelcontextprotocol/sdk@1.32.1 → cross-spawn`. Advisories: `GHSA-ghv9-86vm-4v8m`, `GHSA-m6qr-m48x-3xhh`, `GHSA-w3gc-668g-rf8f`. A semver-compatible fix exists at `7.1.1`, but the current lock node is shared with the legacy NestJS toolchain; updating it would also change that dependency tree.
  - `glob@13.0.7`, high, at `@angular/cli@21.2.34 → pacote@21.5.1 → @npmcli/package-json@7.0.5 → glob` and `pacote → cacache → glob`. Advisories: `GHSA-5j98-mcp5-4vw2`, `GHSA-3g3m-2fjr-6pw4`, `GHSA-qxr8-q827-836c`, `GHSA-c6wh-w8c3-cv3g`. The current CLI dependency chain has no compatible patched `glob` release.
  - `tar@7.5.24`, high, at `@angular/cli@21.2.34 → pacote@21.5.1 → tar` and `pacote → @npmcli/run-script → node-gyp@12.4.0 → tar`. Advisories: `GHSA-25mm-r35j-6hgm`, `GHSA-mhqm-9wj8-w7r4`, `GHSA-jmj2-9c5q-vw73`, `GHSA-hqgx-p3r3-2cfg`, `GHSA-gvrf-jx37-rjv5`, `GHSA-6wwr-g865-f46r`, `GHSA-4pf9-5fpx-xmr6`, `GHSA-3wwj-8j6r-q339`, `GHSA-98v3-7xjr-fg83`, `GHSA-wpwg-r92p-fjjh`, `GHSA-rgjp-p5j7-w36x`, `GHSA-qv2w-fc3h-pm27`, `GHSA-p96f-8xj2-g85p`, `GHSA-mpg7-vg3p-wc3m`, `GHSA-ffhw-4r4q-5cwv`, `GHSA-7c32-79xj-j3jp`, `GHSA-72fp-85cc-g945`, `GHSA-xm6h-2993-3ch9`, `GHSA-9hmx-4f52-v64x`, `GHSA-5qxq-cgm8-6j7r`, `GHSA-343g-5v7x-x325`, `GHSA-9239-v992-p74f`. The current `pacote` chain requires tar 7.x; tar 8 is a major-version change.
- **Exposure:** These are Angular CLI/build/package-fetch tooling dependencies, not browser runtime packages. `cross-spawn` presents Windows command/argument injection risk when the CLI invokes batch files; `glob` affects CLI package discovery/pattern matching; `tar` affects archive extraction and can expose a developer/CI build host to traversal or denial of service when processing attacker-controlled archives. The production bundle itself does not include these tools.
- **Related remediation:** MapLibre was upgraded to `5.24.2`, addressing its previous direct critical finding `GHSA-jrc7-96c5-q579` / `CVE-2026-85061`. Angular was upgraded sequentially to 21.2.28 (LTS); the official application-builder migration removed the old Webpack dev-server chain. Angular 22's CLI is a possible broader remediation route, but the deprecated `lucide-angular@1.0.0` peer range ends at Angular 21 and its replacement has a different icon API.
- **Disposition / owner action:** Keep the workflow failing and Phase 01 BLOCKED. The owner must either authorize a minimal shared `cross-spawn` patch despite its legacy-backend impact and approve a compatible upstream CLI route for `glob`/`tar`, or approve the Angular 22 plus icon-library migration. Do not waive these findings or start Phase 02.

## OPS-001 — BLOCKED — Docker Compose runtime unavailable

- **Status:** BLOCKED by environment.
- **Evidence:** `docker compose version` returns `docker: unknown command: docker compose`.
- **Impact:** `compose.yaml` was syntax-reviewed, but `docker compose up` and its healthcheck were not exercised. An isolated PostGIS container was tested directly and responded successfully.
- **Disposition:** Re-run the Compose smoke when the CLI/plugin is available.

## BROWSER-001 — BLOCKED — Fixture-backed browser smoke unavailable

- **Status:** BLOCKED by local browser/network boundaries.
- **Evidence:** The Angular dev server built and listened on port 4200, but the Playwright browser service could not connect to `127.0.0.1:4200`. The app's proxy also logged `ECONNREFUSED` for the unavailable legacy backend at `127.0.0.1:3000`.
- **Impact:** No desktop/mobile visual smoke or fixture-backed browser result is claimed. The 38 Node logical tests are not a browser/backend integration test.
- **Disposition:** Run the smoke from a browser environment with an approved fixture API; do not treat it as full backend integration.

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
