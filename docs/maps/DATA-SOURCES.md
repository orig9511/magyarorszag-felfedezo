# Geographic inputs and redistribution

## Selected source

Use the OSM-derived Protomaps Basemap v4.15.2 build dated 2026-12-22, with Natural Earth for low-zoom geography. The upstream archive reported 140521408980 bytes. Extraction read ranges only. The national envelope **15.3,44.9,24,49.5** covers Hungary and continues into neighbouring countries. Tile-edge overlap can extend visible coverage past the nominal envelope.

| Approach | Decision |
| --- | --- |
| Immutable Protomaps plus PMTiles extract | Selected. Preserves an existing worldwide schema, labels and cross-border coverage without running a planet build. It preserves upstream simplification. |
| Prepared OSM-derived PMTiles extract | Acceptable with an approved version, source ETag, SHA-256, license and compatible schema. The fetch path verifies them. |
| Geofabrik OSM PBF plus Planetiler | Reproducible regional-build option if custom detail becomes necessary. Hungary-only PBF needs neighbouring coverage or a broader source. Planetiler is also used upstream for Protomaps. Building from PBF adds compute and schema operations. |
| Geofabrik plus Tilemaker | Viable generator for a custom Lua schema. Requires separate style and coverage validation and enough resources for the chosen regional extent. |

Visible features include land, urban use, waterways, roads, railway lines, buildings, places and selected transport labels where present at the chosen zoom. z12 overzoom cannot recover source building footprints, pedestrian areas, minor streets or local POIs dropped upstream. Treat z13 or z14 as a separate detail tier with different CDN assumptions. Events, attractions, businesses and partner locations use the independent MOMAP API whenever supplied there.

| Archive | Bounds | Retained zoom | Actual bytes | Acquisition |
| --- | --- | --- | --- | --- |
| National launch candidate | 15.3, 44.9, 24, 49.5 | 0–12 | **331,865,426** | 112 upstream requests, about 348 MB transferred and 28.6 s end-to-end including checks on this cloud host |
| Budapest–Debrecen pilot strip | 18.94, 47.4099999, 21.73, 47.61 | 0–12 | **7,019,153** | 51 upstream requests, about 7.3 MB transferred and approximately 9 s extraction |
| Same pilot strip at higher detail | Same pilot envelope | 0–14 | **22,637,952** | 86 requests, about 24 MB transferred and 17.7 s including validation |
| Small CI fixture | Same pilot envelope | 0–6 | **759,256** | Verified licensed extract with its manifest |

National SHA-256 **fd7b981c06f6e25693c29aee676c8c76a78bf40958d49b8381c77b614706dbe8**. Pilot SHA-256 **4618b2b28521e373ae1e18388112b07e97f1b13ae0190b87b5da4269b24eb79f**. The higher-detail pilot SHA-256 is **8c39aba45cac4a52139f73f4880008f2f021ac8b68c99089da842211f23264ab**. National and pilot outputs are workspace files outside Git. Dry-run projections for the same national extent were about 634 MB at z13 and 1.2 GB at z14. Those zoom levels were not generated for the national envelope. Generation peak memory was not measured. Provide the declared output budget plus at least 32 MiB of free space, extra room for retained versions, and stable network. The measured duration is a cold extraction on this workspace and is not a VPS SLA.

[Protomaps downloads](https://docs.protomaps.com/basemaps/downloads) · [Geofabrik Hungary](https://download.geofabrik.de/europe/hungary.html) · [Planetiler](https://github.com/onthegomap/planetiler) · [Tilemaker](https://github.com/systemed/tilemaker)

## Licensing and dataset separation

- **OpenStreetMap and extract.** ODbL 1.0 permits commercial use, copying and adaptation with attribution and applicable share-alike. Treat a distributed regional extract containing substantial OSM data as an ODbL derivative database. Distribute the immutable PMTiles and manifest under ODbL, preserve notices, provide an ODbL link, and document the source and extraction method. The app map displays linked OpenStreetMap credit. Include that credit in exported screenshots. For a produced work from a derived database, provide the applicable machine-readable database or means of reconstruction as required. Verify final legal classification and any upstream extra data before production.
- **Natural Earth.** Public-domain low-zoom source. Attribution is appreciated. Its terms do not grant rights to the OSM-derived data layered above it.
- **Software and style.** Apply software licenses separately from map data. MapLibre GL JS and JavaScript PMTiles declare BSD-3-Clause. The upstream go-pmtiles release carries its own BSD license. The map uses MOMAP-authored styles and no third-party sprite or geographic icon set. Preserve installed package notices when redistributing bundles and tools.
- **Fonts.** Mirrored Noto Sans Regular glyph PBFs come from pinned Protomaps basemaps-assets 028c18f713baecad011301ff7a69acc39bcc2ae7. Keep the SIL Open Font License 1.1 and upstream notice in public assets. Hungarian accented labels use the included Latin Extended range.
- **MOMAP data.** Geometric API overlays, publisher events, businesses, partners and POIs stay in independently managed API/snapshot datasets. No proprietary records are appended to or derived from the archive pipeline. If datasets are ever combined into one derivative database, reassess share-alike before distribution.
- **Administrative overlays.** Continue displaying the API's county provenance and attribution. Retain the import and license evidence for the dataset actually used. This change made no new claim about current Supabase county or settlement rights and bundled no administrative overlay dataset.
- **Fixture.** The 759 KB region archive is from the exact pinned ODbL build and carries the same conditions. Its manifest records upstream source, version and extraction. No personal or MOMAP dynamic data is bundled.

[OSM copyright and attribution](https://www.openstreetmap.org/copyright) · [ODbL legal text](https://opendatacommons.org/licenses/odbl/1-0/) · [OSMF attribution guidelines](https://osmfoundation.org/wiki/Licence/Attribution_Guidelines) · [Natural Earth terms](https://www.naturalearthdata.com/about/terms-of-use/) · [Pinned glyph assets](https://github.com/protomaps/basemaps-assets/tree/028c18f713baecad011301ff7a69acc39bcc2ae7/fonts)
