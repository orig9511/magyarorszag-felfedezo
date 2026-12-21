# Momap — Magyarország Felfedezője

Premium map-first tourism and local discovery platform for Hungary.

## Active Momap 2.0 Development Setup

### Prerequisites

- .NET 10 SDK
- Node.js 22+
- Docker Compose
- Git

### Quick Start

1. **Clone the repository:**

   ```bash
   git clone https://github.com/orig9511/magyarorszag-felfedezo.git
   cd magyarorszag-felfedezo
   ```

2. **Copy the environment file:**

   ```bash
   cp .env.example .env
   ```

3. **Start the local PostGIS service:**

   ```bash
   docker compose up -d postgis
   ```

4. **Install and run the standalone Angular frontend:**

   ```bash
   npm ci --prefix apps/frontend
   npm run dev --prefix apps/frontend
   ```

5. **Run the .NET foundation API in a second terminal:**

   ```bash
   set -a
   . ./.env
   set +a
   dotnet tool restore
   dotnet tool run dotnet-ef database update --project services/Momap.Infrastructure --startup-project services/Momap.Api --context MomapDbContext
   dotnet run --project services/Momap.Api
   ```

6. **Run the Data Engine in a third terminal (optional):**

   ```bash
   set -a
   . ./.env
   set +a
   dotnet run --project services/Momap.DataEngine
   ```

   The worker is disabled by default. Keep `Momap__DataEngine__Enabled` and `MOMAP_SCRAPING_NETWORK_ENABLED` false unless a source has been explicitly reviewed and approved, and its host is allowlisted. Fixture transports are test-only; no live source is activated by the quick start.

The frontend is served at `http://localhost:4200` and proxies `/api` to the ASP.NET Core API at `http://localhost:5278`. The API exposes `/health/live`, `/health/ready`, development-only Swagger, and read-only public geography, settlement, POI, event, and published-guide endpoints under both `/api/v1` and the Angular-compatible `/api` routes. Health readiness confirms process startup only; it does not assert database connectivity. The API does not auto-apply migrations or seed data. No official county geometries are bundled; Phase 02 test fixtures are synthetic and test-only.

### Project Structure

```
├── apps/
│   └── frontend/         # Standalone Angular project and package-lock.json
├── services/             # ASP.NET Core modular monolith and DataEngine
├── tests/                # .NET unit, integration, and contract tests
├── compose.yaml          # Isolated PostGIS development service
├── dotnet-tools.json     # Pinned EF Core migration CLI
├── package.json          # Convenience scripts; no npm workspaces/dependencies
└── README.md
```

### Legacy backend reference

The NestJS backend is not part of the active source tree, npm workspace, Docker setup, or CI. Its complete 96-file tree is preserved in the integrated `main` Git history at commit `bd8c9f9c4af1a1f704534ab2ce1054654aab06b6`; inspect a file without restoring it into the active tree with `git show bd8c9f9c4af1a1f704534ab2ce1054654aab06b6:apps/backend/<path>`. The .NET implementation is being built independently from that historical business/API reference.

### Legacy API contract (historical; not served by the active system)

#### Counties

- `GET /api/counties` — List all counties
- `GET /api/counties/:id` — Get county details
- `GET /api/counties/:id/geometry` — Get county geometry (GeoJSON)

#### Points of Interest (POIs)

- `GET /api/pois/viewport?minLat=X&maxLat=Y&minLng=A&maxLng=B&categories=C&countyId=D` — Get POIs in viewport
- `GET /api/pois/:id` — Get POI details

### Legacy database schema (historical; not active)

**Counties Table:**

- `id` (UUID, primary key)
- `name` (varchar, Hungarian name)
- `name_en` (varchar, English name)
- `code` (varchar, ISO 3166-2 code)
- `geometry` (MultiPolygon, 4326 SRID)
- `active` (boolean)
- `created_at` (timestamp)

**POIs Table:**

- `id` (UUID, primary key)
- `name` (varchar)
- `description` (text)
- `category` (varchar: attraction, restaurant, accommodation, event, etc.)
- `location` (Point, 4326 SRID)
- `county_id` (UUID, foreign key)
- `address`, `phone`, `website`, `image_url`
- `source` (varchar: osm, wikidata, lechner, etc.)
- `source_id` (varchar, external ID)
- `sponsored` (boolean)
- `owner_id` (UUID, optional)
- `created_at`, `updated_at` (timestamp)

### Development Workflow

1. Make frontend changes under `apps/frontend`; `npm run dev --prefix apps/frontend` enables Angular reload.
2. Make API changes under `services/`; run the API with `dotnet run --project services/Momap.Api`.
3. Database schema changes belong to the versioned EF migration workflow; restore the pinned local CLI with `dotnet tool restore` and use the `MomapDbContext` in `services/Momap.Infrastructure`. The design-time factory requires `ConnectionStrings__Momap`; point it only at an isolated local development/test database. The NestJS migration files are historical reference only.

### Running Tests

The .NET integration suite requires an isolated PostGIS database on loopback. Create it once in the Compose service, then load the local-only `.env` values and point tests at the dedicated `momap_test_*` database:

```bash
npm test
docker compose exec -T postgis createdb -U momap momap_test_phase02
set -a
. ./.env
set +a
export MOMAP_TEST_DB="Host=127.0.0.1;Port=${MOMAP_DB_PORT};Database=momap_test_phase02;Username=${MOMAP_DB_USER};Password=${MOMAP_DB_PASSWORD}"
export ConnectionStrings__Momap="$MOMAP_TEST_DB"
dotnet test Momap.sln --no-restore
```

The integration-test fixture refuses non-loopback hosts and database names not prefixed with `momap_test_`; it applies EF migrations only to that database. The fixture data is synthetic and is not an official Hungarian boundary dataset.

### Linting

```bash
# Frontend lint configuration is not currently established.
```

### Building for Production

```bash
npm run build
dotnet build Momap.sln -warnaserror
```

The npm build script builds only the frontend. The .NET command builds the API solution.

### Key Technologies

- **Frontend:** Angular 22, MapLibre GL JS 5, TypeScript
- **Backend:** ASP.NET Core 10, EF Core, Npgsql, NetTopologySuite
- **Database:** PostgreSQL 17 with PostGIS extension
- **Worker:** .NET DataEngine supports staged event review and versioned local snapshots; no admin UI or live fetching is enabled

### Geographic Data

- **County Boundaries:** Lechner INSPIRE dataset (CC BY 4.0), with OSM cross-reference
- **POIs:** OpenStreetMap, Wikidata, official tourism APIs (Debrecen, Budapest focus)
- **Tiles:** MapLibre GL JS, self-hosted Protomaps (preferred) or Stadia/MapTiler fallback

### Data Attribution

- OpenStreetMap contributors (ODbL)
- Lechner Knowledge Centre (CC BY 4.0)
- Wikidata contributors (CC0)

### Roadmap

- **Phase 1 (MVP):** Debrecen/Hajdú-Bihar county, basic POI display, category filters
- **Phase 2:** Budapest, Directus CMS integration, event ingestion
- **Phase 3:** Remaining counties, advanced filtering, user submissions
- **Phase 4:** Monetization (business accounts, sponsored listings)

### Common Issues

**Database connection error:**

```bash
docker compose logs postgis
```

**Port already in use:**

```bash
docker compose ps
```

### Contributing

See `CLAUDE.md` for architecture and development guidelines.

### License

This project is proprietary and closed-source.

---

**Status:** Initial implementation (Phase 1 MVP) — Debrecen/Hajdú-Bihar edition

## Local environment notes

`.env.example` contains placeholders for Compose variables; ASP.NET Core does not load dotenv files automatically. Keep real local credentials in ignored `.env`/user-secrets or environment variables. Use only a local development database:
```bash
cp .env.example .env
# Replace the placeholder MOMAP_DB_PASSWORD in the local, ignored .env file.
docker compose up -d postgis
dotnet restore Momap.sln --locked-mode
dotnet build Momap.sln --no-restore -warnaserror
# Create the isolated test DB once; adjust the -U value if MOMAP_DB_USER differs.
docker compose exec -T postgis createdb -U momap momap_test_phase02
set -a
. ./.env
set +a
export MOMAP_TEST_DB="Host=127.0.0.1;Port=${MOMAP_DB_PORT};Database=momap_test_phase02;Username=${MOMAP_DB_USER};Password=${MOMAP_DB_PASSWORD}"
dotnet test Momap.sln --no-restore
npm ci --prefix apps/frontend
npm run build --prefix apps/frontend
node --test apps/frontend/tests/discovery.test.cjs
dotnet run --project services/Momap.Api
```

The API exposes `/health/live`, `/health/ready` and development-only Swagger at `/swagger`. Readiness confirms process startup only; it does not assert database connectivity. EF schema migrations are versioned and are not applied automatically at API startup. External scraping remains disabled. `compose.yaml` starts an isolated PostGIS development service. The standalone frontend lockfile is `apps/frontend/package-lock.json`.
