# Budapest–Debrecen POI pilot

| Input | Observation |
| --- | --- |
| Geofabrik dated extract | [hungary-261223.osm.pbf](https://download.geofabrik.de/europe/hungary/hungary-261223.osm.pbf), 333,615,270 bytes, upstream ETag `"13e290a6-663563071303a"` |
| PBF data timestamp | 2026-12-23T21:21:27Z, replication sequence 5009 |
| PBF SHA-256 | `92a2355616781ec2e93ea295e7425ee67ed0391823cb78a22e17707d53690092` |
| Selected geographic scope | [Budapest relation 37244](https://www.openstreetmap.org/relation/37244) and [Debrecen relation 1444234](https://www.openstreetmap.org/relation/1444234) |
| Candidate batch | **500 Budapest + 213 Debrecen** named POIs and two independently sourced city anchors |
| Batch SHA-256 | `a8c55407962e32fa9e3ae16ba0af9f61c4621251a63178385efd4694884551f3` |
| Dry run on local PostGIS 3.3.7 | **712 accepted, 1 excluded**. A Budapest viewpoint, OSM `node/3011246165`, did not match exactly one county and the expected city under the read-back display geometries. Keep it excluded pending authoritative full-geometry verification. |
| Live database / scraping / paid AI | **NOT_RUN.** No staging DB writes, event fabrication, scheduled fetches or provider calls. |

The offline extractor uses named OSM nodes, tagged ways and eligible named multipolygon relations. A representative point stays inside each accepted areal feature. All points must fall inside an OSM city administrative boundary. The import then uses independent PostGIS county coverage, nonambiguous assignment, a named city anchor and normalized MOMAP category. Close same-name/category records and repeated external IDs are excluded. Content fingerprints catch changed previously staged records. Review and reconcile replacements separately to preserve old snapshots.

The public pilot is limited to name, location, category and provenance for each record. Websites, images, descriptions, hours and events were omitted wherever the reviewed source did not establish them. Real landmarks should be spot-checked with source URLs and the license reviewed before publicity. The file is derived from ODbL data and is intentionally kept outside the Git repository. The public launch procedure includes publishing the accepted derivative under ODbL, with an attribution notice and download link. See [data inventory](DATA-INVENTORY.md).

## Reproduce the input

~~~bash
python3 -m pip install osmium==4.2.0 shapely==2.1.2
curl -fL 'https://download.geofabrik.de/europe/hungary/hungary-261223.osm.pbf' -o hungary-261223.osm.pbf
python3 scripts/presentation/extract-osm-pilot.py hungary-261223.osm.pbf osm-pilot.json \
  --sha256 92a2355616781ec2e93ea295e7425ee67ed0391823cb78a22e17707d53690092 --version 2026-12-24
sha256sum osm-pilot.json
~~~

If Geofabrik prunes the dated file, restore the pinned PBF from the owner’s archive. Use a new version and checksum for any substitute. The generation date preserves the dated source identification above. Review tags and source rights separately on a new extract.

For a reviewed CSV, use columns `externalId,name,category,city,longitude,latitude,url`. For RFC 7946 GeoJSON provide those properties except coordinates on each Point feature and let the converter read coordinate order. Supported categories are `attraction`, `nature`, `restaurant`, `accommodation` and `other`. The optional settlements JSON contains a name in `city`, `externalId`, longitude and latitude. Without a verified anchor, omit the `city` value to allow county-only assignment. When converting municipal or Wikidata sources, choose approved names, categories and source URLs explicitly. No generic network adapter is activated.

~~~bash
python3 scripts/presentation/convert-poi-batch.py reviewed.geojson batch.json \
  --source-id "$APPROVED_SOURCE_UUID" --source-version "$SOURCE_VERSION" --settlements reviewed-anchors.json
~~~

Run the checks against a fresh loopback database with `momap_staging` and real counties. The local-only rehearsal script validates dry-run isolation, repeated staging, atomic publication, repeated publication and a verified snapshot rollback in both directions. See [verification](TEST-REPORT.md) and [owner procedure](DEPLOYMENT.md).
