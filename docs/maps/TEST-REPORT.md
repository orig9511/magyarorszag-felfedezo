# Verification and measured map behavior

## Measured in local Chromium with software WebGL

The national test served the generated 331,865,426-byte z0–12 PMTiles archive over a real cross-origin loopback range server. API responses were synthetic. Time excludes the previously generated archive and includes the browser actions described below. A ready signal represents MapLibre's source-readiness event and visible attribution. It is not a GPU frame presentation metric.

| Scenario | National measured result | CI fixture observed locally |
| --- | --- | --- |
| Desktop Hungary overview | Ready in 2.65 s | Ready in 2.62 s |
| Budapest selection, event popup, theme, two pans and zoom operations | 22 ranges, 1,652,559 bytes across desktop session. Theme interaction 539 ms including Playwright click and settle. Selected county and popup stayed present. | 4 ranges, 393,115 bytes. Theme interaction 620 ms. |
| Desktop browser resources | 24.36 MB JS heap and 3.60 cumulative seconds of task time at the end of the session | 20.90 MB JS heap and 3.65 cumulative task seconds |
| Mobile Debrecen with artificial 150 ms delay per byte-range response | Ready in 2.73 s. 4 ranges received by that measurement, totalling 128,054 bytes. | Ready in 2.44 s. 2 ranges and 141,961 bytes at the measurement. |
| 1,000 co-located synthetic events | One native button at the observed current clustering/zoom | One native button |
| Unavailable archive | Geometry stayed available. Retry recovered | Same |

These are single-run engineering measurements with software GPU and a loopback server, not mobile-device or R2 guarantees. They exclude total browser/GPU memory and frame-rate profiling. Repeat on the owner device and include extended panning and disperse events. Budget a 5 s local readiness target, under 35 range requests and 2 MiB over the measured desktop path, and no new map instance or viewport refetch from theme changes. The test allows greater timing variability on hosted runners while rejecting failures. Retain the application's 500 kB initial bundle warning. The measured initial Angular build was 460.21 kB raw and about 111.5 kB transferred. The roughly 242 kB compressed MapLibre dependency is lazy.

## Reproduce

~~~bash
npm ci --prefix apps/frontend
npm run build --prefix apps/frontend
npm test --prefix apps/frontend
python3 scripts/maps/test-archive.py
MOMAP_CHROMIUM_PATH=/usr/bin/chromium MOMAP_MAP_ARTIFACTS=/tmp/momap-map-screens \
  npm run test:maps-browser --prefix apps/frontend
~~~

Set MOMAP_MAP_FIXTURE to a local manifest to replay against the national or pilot archive. The browser test checks no unexpected external calls or console errors in healthy scenarios. The outage fixture deliberately issues a 404 and requires successful retry. The glyph test decodes the distributed protobuf range and verifies all four Hungarian double-acute code points. Browser scenarios cover desktop, mobile, county navigation, zoom/pan, theme, marker interaction, outage, clustering and a separate immutable archive on reload.

The production Angular build, explicit TypeScript, unit and local browser results and the exact hosted run are linked from the draft PR. Existing MapLibre, QR and polygon-clipping CommonJS warnings remain on the production build. Application-style security review used dependency advisories, CSP checks and bounded network responses. Provider CDN hit behavior and field-network performance remain unverified.

Generated browser screenshots are uploaded as **momap-map-screens** on the hosted workflow. The national rehearsal held **hungary-light.png**, **budapest-dark.png** and **debrecen-mobile.png** in the workspace outside Git.
