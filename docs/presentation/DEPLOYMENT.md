# Owner-operated staging presentation

Keep `momap.hu` and the existing staging API release in place while repairing Pages and preparing the pilot. The frontend works against RC1's existing canonical API, with geometry-only or configurable OpenFreeMap as the basemap. PMTiles/R2 can activate later. Deploy only the exact reviewed candidate after owner approval. Complete the private schema/TLS and encrypted backup/restore gates in [STAGING-RC1-OWNER.md](../STAGING-RC1-OWNER.md) before approving any live writes. Keep API auth, MFA, CSRF, exact CORS, the read-only runtime role and Tunnel protection unchanged.

## 1. Build and verify the staging frontend

~~~bash
git checkout --detach "$REVIEWED_PRESENTATION_SHA"
test "$(git rev-parse HEAD)" = "$REVIEWED_PRESENTATION_SHA"
MOMAP_BASEMAP_FALLBACK=openfreemap scripts/build-staging-pages.sh frontend https://api.momap.online
grep -F 'https://api.momap.online' apps/frontend/dist/browser/assets/runtime-config.js
grep -F 'assets/runtime-config.js' apps/frontend/dist/browser/index.html
sha256sum apps/frontend/dist/browser/assets/runtime-config.js
~~~

Build output is `apps/frontend/dist/browser`. Confirm that the target Pages project and deployment alias are staging-only and record the currently served Pages deployment ID. Publish these assets only to the approved staging target via the owner's existing Pages procedure. Preserve `_headers` and `_redirects`. A separate Pages project is safer if the existing project also serves `momap.hu`. Validate that `https://momap.online/assets/runtime-config.js` serves JavaScript with no-store rather than an HTML rewrite. Use the existing exact CORS origin `https://momap.online`; a Pages preview alias needs its own review or a protected proxy, and must never be granted admin CORS privileges from this change.

No ingress changes are required for the observed canonical routes. If the owner’s Nginx installation has an explicit route allowlist, allow only GET/HEAD/OPTIONS on `/api/v1/counties`, `/api/v1/counties/<valid-id>/geometry`, `/api/v1/settlements`, `/api/v1/pois/viewport` and `/api/v1/events/viewport` for this experience. Match anchored public paths independently of `/api/admin`. Validate the existing rule with `sudo nginx -t` and approved access tests. The browser does not need an admin or write route.

## 2. Prepare and review the gated offline import

Use [the import report](IMPORT-REPORT.md) to create the pinned dataset. Separately approve the license manifest and derived database redistribution procedure. Place the source and batch at `/opt/momap/presentation/input`, read-only inside the importer. Keep encrypted backups and the per-release snapshot store outside this directory. The dedicated operator environment file, mode 0600, supplies `ConnectionStrings__Momap` with the authorized staging catalog writer, `SSL Mode=VerifyFull`, a direct/session connection and `Search Path=momap_staging,extensions` as verified. It is separate from the API runtime and migration secrets. Scope its rights to the private schema, required catalog/registry/snapshot writes, and required reads. Keep it out of Git and build context.

~~~bash
# Execute from the reviewed checkout. Use the existing worker Dockerfile and pinned code.
docker build -f services/Momap.DataEngine/Dockerfile -t "momap/worker:$REVIEWED_PRESENTATION_SHA" .
docker image inspect --format '{{.Id}}' "momap/worker:$REVIEWED_PRESENTATION_SHA"
source_hash=$(sha256sum scripts/presentation/osm-source.json | cut -d ' ' -f1)
batch_hash=$(sha256sum /opt/momap/presentation/input/osm-pilot.json | cut -d ' ' -f1)
cp scripts/presentation/osm-source.json /opt/momap/presentation/input/osm-source.json

run_batch() {
  docker run --rm --read-only --tmpfs /tmp \
    --env-file /opt/momap/private/presentation-import.env \
    -e Momap__DataEngine__SnapshotDirectory=/snapshots \
    --mount type=bind,src=/opt/momap/presentation/input,dst=/input,readonly \
    --mount type=bind,src=/opt/momap/presentation/snapshots,dst=/snapshots \
    "momap/worker:$REVIEWED_PRESENTATION_SHA" poi-batch "$@"
}

# Execute only after owner approves source registration and the staging change window.
run_batch register /input/osm-source.json "$source_hash"
run_batch dry-run /input/osm-pilot.json "$batch_hash"
run_batch stage /input/osm-pilot.json "$batch_hash"
run_batch stage /input/osm-pilot.json "$batch_hash"
~~~

The dry run performs no catalog writes. The first stage creates drafts; the repeated stage reports `added: 0` and counts unchanged rows. Review skips, source links, category coverage, county assignments and true full-resolution staging boundaries. Document the accepted rows and make the ODbL derivative available under the applicable license before public publication. Schedule no scraping, event generation or AI activity.

~~~bash
# Requires the owner's separate approval of the staged batch and recorded checksum.
run_batch publish /input/osm-pilot.json "$batch_hash" | tee /opt/momap/presentation/publication.json
jq '{published,snapshot,previousSnapshot,skipped}' /opt/momap/presentation/publication.json
~~~

The one-off importer promotes reviewed staged POIs and switches the snapshot atomically. It creates a rollback snapshot if this schema has no published snapshot. Keep the prior snapshot manifest and verify the before/after API readback. An identical second publish is a no-op. Publication does not require an API container restart or a database migration. The existing RC1 API supports the pilot and frontend read contracts. The candidate API adds accent-insensitive matching against normalized settlement names. Deploy the reviewed candidate API separately through the existing RC1 procedure if that enhancement is needed on staging. No new migration is required.

## 3. Staging smoke, optional PMTiles and rollback

~~~bash
curl -fsS https://api.momap.online/health/ready
curl -fsS -H 'Origin: https://momap.online' https://api.momap.online/api/v1/counties | jq 'length'
curl -fsS 'https://api.momap.online/api/v1/settlements?q=Debrecen&limit=5' | jq '.items[].name'
curl -fsS 'https://api.momap.online/api/v1/pois/viewport?minLat=47.44&maxLat=47.57&minLng=18.98&maxLng=19.17&limit=1000' \
  | jq '{snapshotVersion, count: (.items|length)}'
curl -fsS 'https://api.momap.online/api/v1/pois/viewport?minLat=47.46&maxLat=47.61&minLng=21.52&maxLng=21.74&limit=1000' \
  | jq '{snapshotVersion, count: (.items|length)}'
curl -sS -o /dev/null -w '%{http_code}\n' https://api.momap.online/api/admin/session
~~~

Expect ready, 20 administrative units, a real settlement, a nonzero count and a published snapshot ID per city, and denied or Access-challenged unauthenticated admin access. Verify mouse drag and zoom, mobile controls, county selection/search, city links, filters, POI attribution and detail, and empty event state. Record exact deployment ID and build digest. After separate approval, use the [R2 procedure](../maps/DEPLOYMENT.md) with the reviewed archive. Before setting `MOMAP_BASEMAP_ARCHIVE`, validate actual edge Range, CORS, ETag, complete SHA-256 and cache behavior. Keep `MOMAP_BASEMAP_FALLBACK=openfreemap` until these checks pass. The fallback uses only the fixed OpenFreeMap TileJSON/tile origin and local glyphs.

To roll back Pages, restore the previous deployment ID and compare the configured API origin. To roll back POIs, use the recorded prior snapshot from the same manifest directory.

~~~bash
previous=$(jq -er '.previousSnapshot' /opt/momap/presentation/publication.json)
run_batch rollback "$previous" --apply
~~~

Snapshot rollback restores public POI membership. It intentionally retains provenance, drafts, settlement anchors and manifest files. For an exact database restoration, use the prior encrypted backup in a separately restored project per the owner runbook. Do not remove live data to undo the presentation release.
