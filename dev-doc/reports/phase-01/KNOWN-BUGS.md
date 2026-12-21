# Phase 01 — Known issues and limitations

## SEC-001 — BLOCKING — Frontend build-tool dependency advisories

- **Status:** OPEN / BLOCKING. No high or critical risk was accepted.
- **Gate correction:** The former `scripts/audit-frontend-dependencies.cjs` assigned the monorepo package's maximum severity to every node of that package name and omitted peer dependencies. It therefore mislabeled the frontend's `glob@13.0.7` nodes as high (the high `glob@10.4.5` node belongs to NestJS) and missed peer-reachable `body-parser` and `picomatch`. The workflow now uses `npm audit --workspace=apps/frontend --audit-level=high`, which evaluates npm's advisory ranges against the selected workspace's lockfile graph, including peer dependencies. Verified locally on the checked-in lockfile: exit 1, one critical and three high findings; `glob@13.0.7` is moderate, not high.
- **Findings and dependency paths:**

| Locked package | Frontend lock path | Exposure / actual condition |
|---|---|---|
| `cross-spawn@7.0.6` — critical | `apps/frontend → @angular/cli@21.2.34 → @modelcontextprotocol/sdk@1.32.1 → cross-spawn` | Development/build tooling. On Windows, attacker-controlled command/arguments reaching a `.cmd`/`.bat` invocation can cause command or argument injection. Patched in `7.1.1` (the latest affected-range fix). The lock node is shared with backend tooling (`eslint`, `jest`/`execa`, and TypeORM's glob chain); an attempted scoped npm override still changed the shared root node. No package update was retained because it would alter the legacy NestJS dependency tree. |
| `body-parser@1.20.4` — high | `apps/frontend → @angular/cli@21.2.34 → @modelcontextprotocol/sdk@1.32.1 → express-rate-limit@8.7.6 → express@4.22.1 → body-parser` (Express peer resolution) | Development/CLI server tooling, not shipped browser code. An invalid configured body limit can disable size enforcement; malformed compressed request bodies with trailing bytes can cause denial of service. Fixed in `1.20.9`. This physical root node is also used by `@nestjs/platform-express`; no shared update was retained. |
| `picomatch@4.0.1` — high | `apps/frontend → @angular/build@21.2.34 → tinyglobby@0.2.15 → fdir@6.5.0 → picomatch` (optional peer resolution) | Build-time glob matching, not shipped browser code. Crafted extglob/POSIX character-class patterns can trigger ReDoS or incorrect matching. The two active advisories are fixed in `4.0.4`; that root node is shared with NestJS CLI/devkit packages, so the scoped override experiment was reverted rather than changing the legacy tree. `GHSA-fc5q-39xc-vjpf` / `CVE-2026-112366` is withdrawn and is not counted as an active finding. |
| `tar@7.5.24` — high | `apps/frontend → @angular/cli@21.2.34 → pacote@21.5.1 → tar`; and `apps/frontend → @angular/cli → pacote → @npmcli/run-script@10.0.4 → node-gyp@12.4.0 → tar` | Development/package-fetch tooling, not browser runtime. Processing attacker-controlled tar archives can cause path/symlink escape, file smuggling/overwrite, hangs, or resource-exhaustion denial of service. No patched `7.x` release exists; fixes require `8.0.0` (one advisory requires `8.0.2`). `tar@8` is a breaking API change (removes callbacks/Node streams and changes sync and entry APIs), while current `pacote` requires `tar@^7`; no safe override was established. |

- **Advisory ranges, CVEs and fixes (official GitHub Advisory Database):**
  - `cross-spawn@7.0.6`: `GHSA-ghv9-86vm-4v8m` / `CVE-2026-137199`, `>=7.0.0 <7.1.0`, fixed `7.1.0`; `GHSA-m6qr-m48x-3xhh` / `CVE-2026-137198`, `>=7.0.4 <7.1.0`, fixed `7.1.0`; `GHSA-w3gc-668g-rf8f` / `CVE-2026-137197`, `>=7.0.0 <7.1.1`, fixed `7.1.1`. The last advisory makes `7.1.1` the required target.
  - `glob@13.0.7`: `GHSA-5j98-mcp5-4vw2` / `CVE-2025-64756`, `>=10.2.0 <10.5.0`, fixed `10.5.0`/`11.1.0` (does not affect 13.0.7); `GHSA-3g3m-2fjr-6pw4` / `CVE-2026-118773`, `>=9.0.0 <13.0.7`, fixed `13.0.7` (not affected at 13.0.7); `GHSA-qxr8-q827-836c` / `CVE-2026-137196`, `>=13.0.5 <=14.0.5`, fixed `14.0.6`; `GHSA-c6wh-w8c3-cv3g` / `CVE-2026-144291`, `<=14.0.5`, fixed `14.0.6`. Only the latter two match the frontend 13.0.7 nodes, and they are moderate.
  - `body-parser@1.20.4`: `GHSA-v422-hmwv-36x6` / `CVE-2026-12590`, `<1.20.6`, fixed `1.20.6`; `GHSA-27r3-jxmh-p828` / `CVE-2026-111181`, `<1.20.9`, fixed `1.20.9`.
  - `picomatch@4.0.1`: `GHSA-3v7f-55p6-f55p` / `CVE-2026-33672` and `GHSA-c2c7-rcm5-vvqj` / `CVE-2026-33671`, both `>=4.0.0 <4.0.4`, fixed `4.0.4`. `GHSA-fc5q-39xc-vjpf` / `CVE-2026-112366` affecting versions through `4.0.7` was withdrawn on 2026-11-18; it is not an active advisory.
  - `tar@7.5.24`: all ranges below match the locked version; the first patched release is `8.0.0`, except `GHSA-7c32-79xj-j3jp` which requires `8.0.2`.

| GHSA / CVE | Vulnerable range | First patched |
|---|---|---|
| GHSA-25mm-r35j-6hgm / CVE-2026-140252 | `>=7.5.22 <8.0.0` | 8.0.0 |
| GHSA-mhqm-9wj8-w7r4 / CVE-2026-140244 | `<8.0.0` | 8.0.0 |
| GHSA-jmj2-9c5q-vw73 / CVE-2026-140245 | `>=7.5.5 <8.0.0` | 8.0.0 |
| GHSA-hqgx-p3r3-2cfg / CVE-2026-140246 | `<8.0.0` | 8.0.0 |
| GHSA-gvrf-jx37-rjv5 / CVE-2026-140247 | `<8.0.0` | 8.0.0 |
| GHSA-6wwr-g865-f46r / CVE-2026-140248 | `>=7.5.22 <8.0.0` | 8.0.0 |
| GHSA-4pf9-5fpx-xmr6 / CVE-2026-140249 | `>=7.5.5 <8.0.0` | 8.0.0 |
| GHSA-3wwj-8j6r-q339 / CVE-2026-140250 | `>=7.5.5 <8.0.0` | 8.0.0 |
| GHSA-98v3-7xjr-fg83 / CVE-2026-140251 | `>=7.5.22 <8.0.0` | 8.0.0 |
| GHSA-wpwg-r92p-fjjh / CVE-2026-140234 | `<8.0.0` | 8.0.0 |
| GHSA-rgjp-p5j7-w36x / CVE-2026-140235 | `>=7.5.0 <8.0.0` | 8.0.0 |
| GHSA-qv2w-fc3h-pm27 / CVE-2026-140236 | `<8.0.0` | 8.0.0 |
| GHSA-p96f-8xj2-g85p / CVE-2026-140237 | `>=7.0.0 <8.0.0` | 8.0.0 |
| GHSA-mpg7-vg3p-wc3m / CVE-2026-140238 | `<8.0.0` | 8.0.0 |
| GHSA-ffhw-4r4q-5cwv / CVE-2026-140239 | `<8.0.0` | 8.0.0 |
| GHSA-7c32-79xj-j3jp / CVE-2026-140240 | `<8.0.2` | 8.0.2 |
| GHSA-72fp-85cc-g945 / CVE-2026-140241 | `>=7.5.22 <8.0.0` | 8.0.0 |
| GHSA-xm6h-2993-3ch9 / CVE-2026-140230 | `<8.0.0` | 8.0.0 |
| GHSA-9hmx-4f52-v64x / CVE-2026-140231 | `<8.0.0` | 8.0.0 |
| GHSA-5qxq-cgm8-6j7r / CVE-2026-140119 | `<8.0.0` | 8.0.0 |
| GHSA-343g-5v7x-x325 / CVE-2026-140118 | `<8.0.0` | 8.0.0 |
| GHSA-9239-v992-p74f / CVE-2026-140229 | `<8.0.0` | 8.0.0 |

- **Sources:** Official advisories: <https://github.com/advisories/GHSA-ghv9-86vm-4v8m>, <https://github.com/advisories/GHSA-m6qr-m48x-3xhh>, <https://github.com/advisories/GHSA-w3gc-668g-rf8f>, <https://github.com/advisories/GHSA-5j98-mcp5-4vw2>, <https://github.com/advisories/GHSA-3g3m-2fjr-6pw4>, <https://github.com/advisories/GHSA-qxr8-q827-836c>, <https://github.com/advisories/GHSA-c6wh-w8c3-cv3g>, <https://github.com/advisories/GHSA-v422-hmwv-36x6>, <https://github.com/advisories/GHSA-27r3-jxmh-p828>, <https://github.com/advisories/GHSA-3v7f-55p6-f55p>, <https://github.com/advisories/GHSA-c2c7-rcm5-vvqj>, and the 22 tar advisory pages named in the table above. Tar 8 breaking changes: <https://github.com/isaacs/node-tar/releases/tag/v8.0.0>.
- **Disposition / owner action:** Keep Phase 01 BLOCKED. No package bump/override is retained because a patch would modify shared NestJS lock nodes, while the tar fix requires a breaking parent-toolchain migration. Owner decision required: authorize changing those shared transitive resolutions (without changing the NestJS manifests) and approve a compatible `pacote`/CLI tar-8 migration, or keep Phase 01 stopped. Do not accept risk, merge, or start Phase 02.

## OPS-001 — PASS — Docker Compose runner smoke

- **Status:** PASS on GitHub Actions runner for head `fa2a74744c8c5fa00746598d1c8fea8c8c69f05e`, run `50777590946`, job `postgis-compose-smoke`.
- **Evidence:** Compose v5.1.3 ran; the PostGIS service started and passed `--wait`; `pg_isready` reported accepting connections; `CREATE EXTENSION postgis` and `postgis_full_version()` succeeded; the container health status was `healthy`; `docker compose down --volumes --remove-orphans` completed and the workflow verified no containers remained.
- **Disposition:** Do not repeat this successful runner smoke without a relevant Compose/configuration change. Local Compose remains unavailable.

## BROWSER-001 — BLOCKED — Fixture-backed Playwright smoke not executed

- **Status:** BLOCKED / NOT RUN on GitHub Actions.
- **Evidence:** The prior local Playwright browser service could not connect to `127.0.0.1:4200`; the Angular proxy also had no legacy backend on `127.0.0.1:3000`. The runner workflow has no Playwright fixture smoke. No deterministic fixture/style route has been validated.
- **Impact:** Landing/explore routes, MapLibre interactions, county and date/category filters, mobile layout, and browser console remain UNVERIFIED. The 38 Node logical tests are not a browser regression test.
- **Disposition:** After the security gate is resolved, implement/run a runner-based deterministic fixture smoke. Do not treat it as real backend integration or redesign unrelated UX.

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
