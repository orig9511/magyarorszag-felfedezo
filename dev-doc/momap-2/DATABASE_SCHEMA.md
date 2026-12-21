# Momap PostgreSQL/PostGIS v1 logical schema
**Szabály:** EF Core migrations authoritative; PostgreSQL `snake_case`, C# PascalCase, public JSON `camelCase`. Publikus kliens közvetlen DB-hozzáférés nélkül. PostgreSQL szerepkörönként minimális jogosultság. Supabase `extensions.postgis` elhelyezés/EF mapping ellenőrzendő. Minden időpont `timestamptz` UTC.
## Core táblák
| Table | Minimális mezők / constraint | Felelős |
|---|---|---|
| counties | id slug PK, name, admin_code UNIQUE, geometry geometry(MultiPolygon,4326), display_geometry, source/licence/version, updated_at | geography |
| settlements | id UUID PK, county_id FK, name, normalized_name, centroid geometry(Point,4326), code, (county_id,code) UNIQUE where code present | geography |
| pois | id UUID PK, county_id FK, settlement_id NULL, name, normalized_name, category, location geometry(Point,4326), description, source_quality, lifecycle_status, published_at, created_at, updated_at, version | catalog |
| poi_sources | id UUID, poi_id FK, source_id FK, external_id/url, first_seen, last_seen, content_hash, license_ref, UNIQUE(source_id,external_id) where external_id nonnull | provenance |
| events | id UUID, canonical_title, normalized_title, description, category, organizer, canonical_status, moderation_status, created_at, updated_at, version | events |
| event_occurrences | id UUID, event_id FK, start_at, end_at, timezone, venue_poi_id NULL, location geometry(Point,4326), county_id, settlement_id, status, published_at, source_verified_at | events |
| event_sources | id UUID, event_id FK, occurrence_id NULL, source_id FK, external_id/url, content_hash, first_seen,last_seen,confidence,license_ref | provenance |
| data_sources | id UUID, name, origin_url, adapter_type, access_method, approval_status, legal_basis, licence_url, attribution, robots_policy, request_budget, monthly_cost_cap, enabled DEFAULT FALSE, owner, reviewed_at | ingestion |
| scrape_runs | id UUID, source_id FK, started_at, completed_at, status, correlation_id, idempotency_key nullable (unique per source), fetched, parsed, accepted, quarantined, deduped, error_code, cost_estimate | ingestion |
| raw_imports | id UUID, run_id FK, source_id FK, external_key, sha256, object_key, fetched_at, expires_at, parse_status | staging |
| staging_records | id UUID, run_id FK, record_type, normalized_json jsonb, fingerprint, quality_score, status, reason_codes jsonb; pending fingerprint UNIQUE | staging |
| review_queue | id UUID, entity_kind, entity_id, reason_codes jsonb, priority, created_at, decided_at, reviewer_id NULL, decision | moderation |
| audit_logs | id UUID, actor_id, action, entity_kind, entity_id, before_hash, after_hash, occurred_at, correlation_id, ip_hash NULL | audit |
| snapshot_versions | id UUID, version TEXT UNIQUE, state, created_at, published_at, manifest_key, checksum, record_count | publication |
| snapshot_items | snapshot_id FK, entity_kind, entity_id, PRIMARY KEY(snapshot_id,entity_kind,entity_id) | publication |
| users | id UUID, email UNIQUE normalized, password_hash or identity provider subject, status, mfa_configured_at, created_at | identity |
| organizations | id UUID, name, kind, status, created_at | partners |
| memberships | user_id FK, organization_id FK, role, status, UNIQUE(user_id,organization_id,role) | identity |
| guides | id UUID, org_id FK, slug UNIQUE, title, status, published_at, version | guides |
| guide_places | guide_id FK, poi_id FK, position, note, PRIMARY KEY(guide_id,poi_id) | guides |
| ad_placements | id UUID, placement_key UNIQUE, advertiser_org_id, kind, starts_at, ends_at, disclosure_label, status | ads |
| administrative_import_runs | id UUID, source_id FK, archive_sha256, importer_version, started_at, completed_at, status, source_crs, target_crs, source_filter, geometry_operations, inserted, updated, unchanged, rejected, error_code | geography |
## Indexek és invariánsok
- `GIST(pois.location)`, `GIST(counties.geometry)`, `GIST(event_occurrences.location)`; `btree(start_at, status, county_id)`; `btree(source_id, external_id)`, pg_trgm index csak mérés és extension check után.
- `CHECK(end_at IS NULL OR end_at >= start_at)`, nem negatív budget, valid UUID/FK, enum/string check, optimistic concurrency row version; `soft-delete/lifecycle_status` publikációt szabályoz, nem fizikai hard-delete.
- Deduplikáció: exact source identity + canonical normalized hash, fuzzy match **nem automatikus SQL UNIQUE**: review queue/confidence threshold, tranzakció és konfliktusteszt; race-safe insert using unique source key, app-level advisory lock / transaction.
- Ingestion scheduling uses a per-source nullable idempotency key and a filtered unique pending-staging fingerprint index; quarantined records are retained and are not blocked by the active-staging dedupe constraint.
- Active moderation work is unique per entity; event canonical/occurrence lifecycle values are constrained, and source identity/provenance remains unique at source and occurrence scope.
- `snapshot_versions` permits exactly one `published` row. Snapshot membership uses `snapshot_items`; retired manifests remain available for checksum-verified last-known-good rollback.
- Event event vs occurrence: többszöri időpont nem duplikált esemény; timezone forrásból megőrzendő, UTC normalizálás.
- Kategóriák/versioned taxonomy külön `categories` table később ha valódi igény; most enum mapping validálás.
- County 19 megye + Budapest = 20 admin elem; import forrás Lechner licence, ellenőrizd a korábbi audit forrásattribúcióját, ne másolj régi hibás seedet.
## Official administrative boundary import
The owner authorizes only this specific dataset: Lechner Tudásközpont, `Administrative Units 2025`, `https://inspire.lechnerkozpont.hu/inspire/atom/data/AdministrativeUnits2025.gpkg.zip`; owner-provided expected SHA-256 `ebac9e448f61a127ee99d8b6537c470756f15694cf938f39778f88ce5324348a`; CC BY 4.0 at `https://creativecommons.org/licenses/by/4.0/`. Filter `namespace = 'HU.AU.CY'`; source CRS EPSG:23700, target EPSG:4326. Preserve Polygon/MultiPolygon topology and validate results.

Use `admin_code` as the unique stable upsert key. Keep existing county IDs; update only changed name/license/source version/geometry and `updated_at`; no-op records must preserve geometry, IDs, and timestamps; never automatically delete rows absent from a later source release. Record archive checksum, import timestamp, importer version, CRS pair, filter, and processing operations in the data-source/import history. This source registration is not permission for other external fetches.

The owner reports preliminary source checks (20 valid boundaries, deterministic geometry transform, Parliament→Budapest, Debrecen center→Hajdú-Bihar); those are not .NET importer tests. The schema and importer history described here are requirements, not implemented tables. As of the current attempt the archive has not been downloaded, hash-verified, or imported; do not mark the import complete or publish its attribution as active data until the importer gates pass.
## Migrációk tervezett sorrendje
M001 extensions + identity; M002 geography; M003 sources/staging; M004 POI + provenance; M005 events/occurrences + provenance; M006 moderation; M007 guides/partners; M008 publication; M009 indexes/constraints. Az adott Phase02-ban minden táblát minimális kontraktussal létrehozni; későbbi fázisok csak additive migration/ADR indoklással.
## Tesztmátrix
Empty database migrate PASS, migrate twice idempotence expectation schema no mutation, FK/check rejects, spatial within/point-in-polygon, pagination deterministic, import county coverage=20, UTC/DST cases, staging quarantine, source duplicate race, backup restore, rollback strategy. Prod rollback esetén forward-fix a szabály; destructive down script tiltott adatos környezeten.
