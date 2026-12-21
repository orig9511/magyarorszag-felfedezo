# Phase 03 changes

- Added versioned public read endpoints for geography, settlements, POIs, events/occurrences, and published guides; preserved legacy frontend route response shapes.
- Added PostGIS spatial filters, bounded cursor pagination, validation, provenance, GeoJSON, SQL-injection coverage, OpenAPI assertions, and spatial query-plan coverage.
- Integrated Angular with the local API proxy and aligned API DTO nullability.
- Added a controlled local map fallback; remote OpenFreeMap rendering remains unverified.
- Fixed mobile cookie-banner/list-toggle overlap and keyboard focus visibility; registered the SVG favicon.
- Updated CI and README test configuration to provide both database connection settings to API and integration-test code.
