# MOMAP basemap architecture

## MAP-00 baseline audit

The base is PR #29 application commit 8b219bec577a3cd9bfbb8a828ebb176d2eee5d2e. Its deployment contract works without bringing in changes from deployment automation cd2b04deae1c3a81c8032f2e0afb1544e036ccbc.

| Surface | Audit and retained behavior |
| --- | --- |
| Rendering | MapLibre GL JS 5.x lazy-loaded in Angular. Explorer, guest map and partner editor used OpenFreeMap Liberty. Explorer also had a plain background fallback. |
| Explorer | Locked, north-up Hungary overview. Active county selection focuses API geometry and unlocks pan and zoom. Mobile switches between map and results. The service removes its map and disconnects its observer on destruction. |
| Dynamic layers | County summary and detail geometry, world mask, native accessible place buttons over a clustered GeoJSON source, popups, events and POIs. County attribution remains separate. Guide maps keep their own markers and public or partner API. |
| API | Counties, county geometry, settlements and viewport endpoints live in the ASP.NET Core API. Public events read a published snapshot. This branch changes neither the API nor its PostgreSQL data or EF migrations. |
| Performance | Queries wait 400 ms after settling and cancel stale requests. POI/event caches have 20 entries and a five-minute freshness window. The county mask processes API geometry and visible map pins are DOM markers. These are likely bottlenecks with high geometry density or when dispersed markers stay unclustered. |
| Runtime and tests | The Pages runtime script supplies the API origin. The baseline explorer had no restrictive Content Security Policy. Discovery tests cover viewport cancellation, filters, masks, cluster buttons and county camera transitions. Browser and range coverage are added here. |

## ADR: use immutable Protomaps v4 PMTiles on direct R2

A versioned archive contains only public base geography. MapLibre requests bounded byte ranges from an owner-controlled public R2 custom domain. Angular owns the styles and glyph paths. Dynamic geometry and published MOMAP records remain in separate sources and keep the original viewport contracts.

Use one shared basemap lifecycle per map and register the PMTiles protocol once. Only actively leased archives may use the protocol. Opening an archive checks its header and range contract. Closing a map releases its archive, aborts outstanding reads, and lets the last consumer discard its directory cache. The map stays usable with local geometry if an archive is absent, invalid or unavailable. Manual retry obtains a new archive lease. External provider fallback remains disabled.

Theme switching changes paint on existing layers. It preserves the MapLibre instance, camera, selected county, visible place features, popup, filters and request streams. Light and Dark use distinct palettes. Hungarian name:hu comes first where supplied by the basemap. Noto Sans glyphs are locally served from a pinned, licensed mirror. No sprite or remotely supplied style URL is required. The border veil remains visible at lower opacity when the archive is ready.

Use direct custom-domain R2 first. A Worker would add another runtime, a separate cache policy and potentially paid requests. Re-evaluate only after observing equivalent range requests, cache misses and R2 operations. Serving public bytes through the ASP.NET API would move traffic to the small VPS.

## Security and failure boundaries

- Runtime config admits hashed paths under /maps/RELEASE/SHA256.pmtiles on the approved tile domains or same origin. Development also permits loopback-to-loopback HTTP. Query strings, credentials, fragments and anonymous third-party providers are rejected.
- The archive client requests a single range, checks 206, exact Content-Range and a strong ETag, and imposes time, response-size, archive-size and zoom limits. It omits credentials and disallows redirects. A changed ETag invalidates cached directories through PMTiles. Full SHA-256 verification happens in the owner pipeline before activation.
- Renderer caches are bounded to 128 map tiles plus a 64-entry PMTiles directory cache per leased URL. Geometry survives source removal. Maintain owner approval for new archives because valid gzip and geometry can still be expensive to parse.
- The public map CSP restricts API and tile origins, scripts and blob workers. Inline styles remain needed for Angular/MapLibre. Partner HTTPS image URLs remain available. Automatic critical CSS inlining is off to avoid an inline boot script.
- R2 bucket administration and uploads are separate from public reads. The browser has no storage credentials. Public bucket content should contain approved map data only. Hashed non-overwritten paths and a restricted trusted origin reduce cache poisoning risk.

[MapLibre protocol](https://maplibre.org/maplibre-gl-js/docs/API/functions/addProtocol/) · [PMTiles v3](https://github.com/protomaps/PMTiles/blob/main/spec/v3/spec.md) · [Protomaps v4 layers](https://docs.protomaps.com/basemaps/layers)
