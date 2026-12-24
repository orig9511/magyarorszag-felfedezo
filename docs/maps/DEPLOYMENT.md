# Owner-operated map deployment

The staged application starts in geometry-only mode unless a reviewed immutable archive URL is configured. This is safe during merge, Pages previews and a tile-service outage. No tunnel, live database or VPS application writes are part of the map rollout.

## Build a monthly archive

On Ubuntu or Ubuntu under WSL, install the official go-pmtiles 1.31.2 CLI on PATH. The downloaded Linux x86-64 archive used in verification had SHA-256 3ed7dbf4ec2e6dfe5e25b6f70d1ffc932729f93c86db353bf514dd71010a312f. For another platform, verify that release asset's own checksum against trusted release evidence. Use an owner-approved OSM-derived dated build. Record the upstream Range ETag and approved date before generation. If they differ, stop for review. A changed upstream version needs a new release label.

~~~bash
SOURCE=https://build.protomaps.com/20261222.pmtiles
ETAG='"3759c5661649c0bdda7c12d267f607df-524"'
BUILD=hu-20261222-z12
OUT=/opt/momap/maps
curl --fail --silent --show-error --range 0-126 -D - -o /dev/null "$SOURCE"

python3 scripts/maps/archive.py extract --source "$SOURCE" --source-etag "$ETAG" \
  --source-version 20261222 --bbox 15.3,44.9,24,49.5 --maxzoom 12 \
  --max-bytes 390000000 --release "$BUILD" --output "$OUT" --dry-run

python3 scripts/maps/archive.py extract --source "$SOURCE" --source-etag "$ETAG" \
  --source-version 20261222 --bbox 15.3,44.9,24,49.5 --maxzoom 12 \
  --max-bytes 390000000 --release "$BUILD" --output "$OUT"

MANIFEST="$OUT/$BUILD/manifest.json"
OBJECT=$(python3 scripts/maps/archive.py verify "$MANIFEST")
~~~

Pass an independent SHA-256 with the fetch subcommand to validate a prepared compatible extract. The extract path verifies source byte-range support, the pinned ETag before and after generation, the PMTiles structure, type, layer schema, bounds, zooms and local checksum. Keep the manifest and immutable archive together. Do not send the 332 MB file to Git or Pages. A failed transfer stages temporary files and does not publish a complete manifest. Review existing artifacts before reusing a release label.

In Windows PowerShell, use Ubuntu under WSL for extraction, publishing and the Pages builder. For a checkout on the C drive, substitute your WSL path:

~~~powershell
$Repo = '/mnt/c/work/magyarorszag-felfedezo'
wsl.exe bash -lc "cd '$Repo' && python3 scripts/maps/archive.py --help"
wsl.exe bash -lc "cd '$Repo' && bash scripts/maps/r2-publish.sh staging setup -"
~~~

The second command is a local dry run. Archive inspection and HTTP verification also run on native Python 3.11+ in PowerShell, so use python with the same arguments when the artifact is on Windows. The extractor's file-size limit uses Linux process limits.

## Stage an archive on R2

1. **Owner approval first.** Review account billing and free limits in Cloudflare R2. Enable R2 only if authorized. Create or choose the Standard bucket momap-tiles-staging. Reserve momap-tiles-production and tiles.momap.hu for a later approval. Never mix stage and production uploads or credentials.
2. On the staging bucket, open **Settings → Custom Domains** and connect **tiles.momap.online** using the already controlled zone. Keep public reads on this dedicated asset hostname. Disable the development r2.dev public endpoint when using the custom domain. No R2 write token or S3 endpoint belongs in the application configuration. Use a short-lived bucket-admin credential for setup/CORS and a separate object read/write credential scoped to this bucket for publishing. Store them in an owner-managed AWS CLI profile.
3. Preview the exact write commands below. Set only MOMAP_R2_ACCOUNT_ID and the chosen AWS profile privately. Perform the write steps only after approval. Apply CORS before uploading. The tool uses conditional object creation and refuses to replace an existing key. It checks full SHA-256 through the public host after verifying parallel ranges. An upload that succeeded before a verification failure must be rechecked with check-http. Do not re-upload over it.
4. In the zone's **Caching → Cache Rules**, match the exact tile hostname and /maps/ path. Allow CDN caching where supported and respect immutable origin headers. Avoid a rule that changes requests to a mutable alias, ignores needed CORS origin variation, transforms archive bytes or forces range responses into an incompatible cache entry. The 512 MB cap is necessary for this tier but does not prove a cache hit.
5. The published bucket needs GET/HEAD for the public archive. The CORS origin is exactly https://momap.online and ExposeHeaders includes Accept-Ranges, Content-Range and ETag. The R2 tool outputs a different exact rule for production. A direct R2 custom domain with cache rules is the initial design. Resort to a Worker only after verifying a specific limitation and approving its operating cost.

~~~bash
scripts/maps/r2-publish.sh staging setup -
scripts/maps/r2-publish.sh staging cors -
scripts/maps/r2-publish.sh staging upload "$MANIFEST"

# Owner-approved writes only. Skip setup if the bucket already exists.
scripts/maps/r2-publish.sh staging setup - --apply
scripts/maps/r2-publish.sh staging cors - --apply
scripts/maps/r2-publish.sh staging upload "$MANIFEST" --apply

python3 scripts/maps/archive.py check-http "$MANIFEST" \
  --origin https://tiles.momap.online --site https://momap.online --full
~~~

Expect matching ETags, 206, exposed range headers, and identical sample bytes and full checksum. Run the lightweight check-http without --full again to observe repeat requests. Compare cache status and age at the same PoP and R2 Class B counts separately. If a valid HTTP test fails, review the custom domain, object type, origin CORS, byte transformations and caching rules. The local development check uses scripts/maps/range-server.py on loopback. It proves the HTTP contract, not actual R2 or CDN caching.

[Cloudflare public R2 buckets](https://developers.cloudflare.com/r2/buckets/public-buckets/) · [R2 CORS](https://developers.cloudflare.com/r2/buckets/cors/) · [R2 S3 conditional operations](https://developers.cloudflare.com/r2/api/s3/api/)

## Activate, verify and roll back

On the reviewed code, generate the public Pages runtime config with the approved exact archive URL. Staging and production config are separate. The build remains reusable: only assets/runtime-config.js needs to change when publishing a new version. Keep its Pages no-store rule and preserve the application CSP. The pinned glyph assets and OFL notice ship with the frontend. The browser fetches no public font CDN.

~~~bash
export MOMAP_BASEMAP_ARCHIVE="https://tiles.momap.online/$OBJECT"
export MOMAP_BASEMAP_THEME=light
scripts/build-staging-pages.sh frontend https://api.momap.online

# For an archive-only change on an already reviewed static output, generate a
# separate file for the approved Pages upload and atomically replace it locally.
node scripts/maps/runtime-config.mjs frontend https://api.momap.online "$MOMAP_BASEMAP_ARCHIVE" light > runtime-config.next.js
mv runtime-config.next.js apps/frontend/dist/browser/assets/runtime-config.js
~~~

For Windows PowerShell, set the build variables within the WSL invocation, or generate runtime-config.next.js with native Node and install it into the reviewed static output. Under Windows PowerShell 5.1 use Node to write the file or specify UTF-8 rather than default UTF-16 output.

Deploy reviewed Pages assets only after owner approval and follow the existing staging deployment guide for API and Access. Verify Hungary, both cities, width on mobile, theme switching and attribution with a clean browser. Confirm normalized rendering of ő, ű, Ő and Ű in supported glyph ranges. Verify county selection, filters, map-position preservation and event/POI taps. Inspect exact allowed origins, only expected network requests, archive failure and retry, TLS, and data usage. Keep the production domain and bucket untouched.

Rollback by restoring the previous immutable URL in the Pages runtime config or restoring the previously reviewed Pages deployment. Keep the prior archive and license notice. An empty archive config deliberately uses the geometry-only map if no healthy prior archive exists. Monitor R2 storage and requests separately from browser ranges and use [the cost model](COST-MODEL.md). Retention lists candidates only:

~~~bash
python3 scripts/maps/archive.py retention --output "$OUT" \
  --active hu-20261222-z12 --rollback PREVIOUS_RELEASE --keep 3
~~~

Compare candidates against Pages previews, rollback and active deployments before explicitly removing a specific object in R2. Never remove the active or rollback archive or automate deletion. Monthly generation starts with choosing a dated Protomaps build and recording its ETag. Repeat validation, browser smoke and approval on each release. There is no scheduled writer or activation workflow.

The presentation branch also supports the owner-selected OpenFreeMap fallback. Set `MOMAP_BASEMAP_FALLBACK=openfreemap` before invoking the staging Pages builder. Without an archive this selects OpenFreeMap immediately. With a reviewed PMTiles URL it uses OpenFreeMap only if the archive fails. Geometry stays usable when either source is unavailable. See the [presentation handoff](../presentation/DEPLOYMENT.md) for staging verification and POI publication.
