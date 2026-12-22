# Migration sequencing and ownership

The integration lead is the sole writer for shared EF migrations during reconciliation. Agent A and Agent B submit model and contract proposals against the candidate. Model and snapshot changes ship together in a reviewed commit. Preserve all applied IDs and review generated SQL for compatibility.

| Order | Migration | Responsibility |
| --- | --- | --- |
| 1 | `20261221145601_InitialDatabase` | PostGIS and baseline application schema |
| 2 | `20261221145950_RequireApprovedSources` | Fail-closed source constraint |
| 3 | `20261221161258_AddIngestionIdempotencyConstraints` | Run and staging concurrency protection |
| 4 | `20261221162425_Phase05QualityPublication` | Quality, moderation and snapshots |
| 5 | `20261221163439_AllowStaleOccurrenceLifecycle` | Expanded occurrence lifecycle |
| 6 | `20261221205729_Phase02AdministrativeImportHistory` | Recovered additive geographic provenance and import history |

The existing model snapshot includes migration 6. The disposable upgrade applied migrations 1–5, then migration 6, and the final model reported no pending changes. Fresh schemas in the integration suite applied all six.

1. Restore Identity as one additive change after the accepted package review. Preserve existing user IDs and membership references. Add EF Identity stores, MFA state, and revocable session persistence. Test legacy users, organization policy, revocation and key rotation in the reviewed deployment configuration.
2. Add durable source rights, acquisition jobs and leases following owner approval of the shared contract. Backfill as unapproved. Keep phase 02 import provenance separate from permission to crawl.
3. Add AI jobs and budget reservations in a later migration only when there is a transactional persistence design. Default paid caps stay zero.
4. Rehearse each change on an empty PostGIS database and a restored disposable copy of the preceding schema. Record schema drift, row preservation, SQL checks, rollback steps and exact SHAs. Backups and production deployment require their own owner authorization.

## Administrative data distribution

Official archive: [AdministrativeUnits2025.gpkg.zip](https://inspire.lechnerkozpont.hu/inspire/atom/data/AdministrativeUnits2025.gpkg.zip). Expected SHA-256 is `ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a`. The rescue and official downloads matched. ZIP contains one 12,533,760-byte GeoPackage, opened from a bounded scratch extraction. Its layer has 3,581 EPSG:23700 multipolygon features. The importer filters `namespace='HU.AU.CY'`, transforms to EPSG:4326 and records hash, license, source and counts. The 20 output administrative identifiers were distinct, with Budapest present and valid effective API geometry for every county.

Credit Lechner Knowledge Center, name the modifying organization and its contact in release attribution, and link CC BY 4.0. The importer records source name and license URL. Confirm the organization attribution language at release. [Publisher metadata](https://inspire.lechnerkozpont.hu/geonetwork/srv/eng/csw?service=CSW&request=GetRecordById&version=2.0.2&outputSchema=http://www.isotc211.org/2005/gmd&elementSetName=full&id=6f267d6b-3ea2-44ad-9eae-04bd55836a2e).
