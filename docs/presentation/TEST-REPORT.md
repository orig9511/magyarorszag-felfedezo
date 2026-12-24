# Presentation verification

Run against the feature branch headed by the draft PR. The PR links the exact hosted run and observed conclusions. Browser tests distinguish the synthetic network/cluster fixture from the real-data rehearsal. The real-data test is explicitly skipped in ordinary CI unless the disposable API is supplied.

| Gate | Result and evidence |
| --- | --- |
| Public staging audit | Chromium reproduced the county error and incorrect HTML response. Canonical HTTPS API returned 20 county geometries. Unauthenticated admin read was Access-challenged. Exact running Pages commit remains owner-side metadata. |
| Backend | Locked .NET 10 restore, warnings-as-errors build and format verified. 62 unit, 42 integration and 8 contract tests passed against fresh PostgreSQL 17.12/PostGIS 3.3.7. Existing seven EF migrations applied to the private-schema pilot. |
| Offline pilot rehearsal | **PASS.** 713 input, 712 accepted and published, 1 reported skip. City assignments were 499 Budapest and 213 Debrecen. Repeated stage added zero and repeated publish promoted zero. SQL verified 712 published rows and 712 matching snapshot members. Verified rollback to the retained baseline and return to the pilot snapshot. |
| Frontend and admin | Production Angular build, 44 frontend logic tests and 1 standalone admin Chromium smoke passed. Frontend and admin audits reported no vulnerabilities. Existing CommonJS optimization notices from MapLibre, QR and polygon clipping remain. |
| Browser | Eight local Chromium scenarios passed using the 331,865,426-byte national archive plus the imported PostGIS pilot. The suite exercised desktop and mobile, verified real POI details with no fabricated event records in the disposable pilot. Visible POI pins and clusters were asserted on the real map. A separate browser smoke loaded the fixed OpenFreeMap tile origin and real POI pins with no console errors. The local API returned 499 Budapest and 213 Debrecen POIs, rejected unauthenticated admin reads with HTTP 401 and rejected POST on the public POI viewport with HTTP 405. The draft PR links exact hosted results and artifacts. |
| External publication | **NOT_RUN.** R2 edge CORS/cache, staging Pages activation and live database writes require explicit owner approval. |

## Repeat the checks

~~~bash
dotnet restore Momap.sln --locked-mode
dotnet build Momap.sln --no-restore -warnaserror
dotnet format Momap.sln --verify-no-changes --no-restore
dotnet list Momap.sln package --vulnerable --include-transitive
# A fresh loopback PostGIS database named momap_test_* is required.
ConnectionStrings__Momap="$MOMAP_TEST_DB" dotnet test Momap.sln --no-build --no-restore

npm ci --prefix apps/frontend
npm run build --prefix apps/frontend
npm test --prefix apps/frontend
npm audit --prefix apps/frontend --audit-level=high
python3 scripts/maps/test-archive.py
npm ci --prefix apps/admin
npm run build --prefix apps/admin
MOMAP_CHROMIUM_PATH=/usr/bin/chromium npm test --prefix apps/admin
npm audit --prefix apps/admin --audit-level=high

MOMAP_CHROMIUM_PATH=/usr/bin/chromium MOMAP_MAP_ARTIFACTS=/tmp/momap-presentation-screens \
  npm run test:maps-browser --prefix apps/frontend
~~~

Set `MOMAP_PRESENTATION_API` to an isolated loopback API serving the published pilot in PostGIS. Set `MOMAP_MAP_FIXTURE` to the verified national manifest to exercise the actual archive instead of the small ODbL CI extract. The local browser harness relays only its fixture calls to the test API. It checks all 20 SVG paths on the landing page, both city routes, accented and unaccented POI search, category filtering, details with attribution and coverage on desktop and mobile. The ordinary suite exercises county-failure pan/zoom and retry, themes, attribution, marker/cluster behavior, slow ranges and archive switching. Screenshot output is written to `MOMAP_MAP_ARTIFACTS`.

To replay the catalog database checks, apply the existing EF migrations into a fresh loopback `momap_test_*` database with the private `momap_staging` schema, PostGIS and real county geometries. Use `scripts/presentation/rehearse-poi-batch.sh` with that database, `scripts/presentation/osm-source.json`, the pinned candidate file, and a fresh evidence directory.

No tested runtime ever pointed at the owner’s hosted database. A disposable public display-geometry read-back was used for the pilot rehearsal. The staging owner should run the dry run against the full canonical geometry before activation.
