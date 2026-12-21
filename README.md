# Momap — Magyarország Felfedezője

Premium map-first tourism and local discovery platform for Hungary.

## Development Setup

### Prerequisites

- Node.js 22+
- Docker and Docker Compose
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

3. **Start the development environment with Docker Compose:**

   ```bash
   docker-compose up
   ```

   This will start:
   - PostgreSQL with PostGIS (port 5432)
   - NestJS backend API (port 3000)
   - Angular frontend (port 4200)

4. **Access the application:**
   - Frontend: http://localhost:4200
   - Backend API: http://localhost:3000
   - PostgreSQL: localhost:5432

### Local Installation (without Docker)

If you prefer to run services locally:

1. **Backend:**

   ```bash
   cd apps/backend
   npm install
   npm run dev
   ```

2. **Frontend:**

   ```bash
   cd apps/frontend
   npm install
   npm run dev
   ```

3. **Database:**
   - Install PostgreSQL 15+ with PostGIS extension
   - Create database: `createdb momap`
   - Load schema: `psql -d momap < apps/backend/src/migrations/001_init.sql`

### Project Structure

```
├── apps/
│   ├── backend/          # NestJS API server
│   │   ├── src/
│   │   │   ├── modules/  # Feature modules (POI, County)
│   │   │   ├── main.ts
│   │   │   └── app.module.ts
│   │   └── package.json
│   └── frontend/         # Angular application
│       ├── src/
│       │   ├── app/
│       │   ├── index.html
│       │   └── main.ts
│       └── package.json
├── docs/
│   └── research/         # Audit documentation
├── docker-compose.yml
├── package.json          # Root package with workspaces
└── README.md
```

### API Endpoints

#### Counties

- `GET /api/counties` — List all counties
- `GET /api/counties/:id` — Get county details
- `GET /api/counties/:id/geometry` — Get county geometry (GeoJSON)

#### Points of Interest (POIs)

- `GET /api/pois/viewport?minLat=X&maxLat=Y&minLng=A&maxLng=B&categories=C&countyId=D` — Get POIs in viewport
- `GET /api/pois/:id` — Get POI details

### Database Schema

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

1. **Make changes** to backend or frontend code
2. **Backend changes** auto-reload via `npm run dev` (NestJS with watch mode)
3. **Frontend changes** auto-reload in the browser via Angular dev server
4. **Database schema changes** require migration files in `apps/backend/src/migrations/`

### Running Tests

```bash
# Run all tests
npm run test

# Run tests for a specific app
npm run test -w apps/backend
npm run test -w apps/frontend
```

### Linting

```bash
# Lint all apps
npm run lint

# Fix linting issues
npm run lint -- --fix
```

### Building for Production

```bash
npm run build
```

This builds both the backend and frontend for production deployment.

### Key Technologies

- **Frontend:** Angular 17, MapLibre GL JS, TypeScript
- **Backend:** NestJS, TypeORM, PostgreSQL
- **Database:** PostgreSQL 17 with PostGIS extension
- **Deployment:** Docker Compose (development), production-ready setup TBD
- **CMS:** Directus (for editorial content, planned for Phase 2)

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
# Ensure PostgreSQL is running and accessible
docker-compose logs postgres
```

**Frontend not connecting to backend:**

- Check that the backend API is running on port 3000
- Verify CORS configuration in `apps/backend/src/main.ts`
- Check proxy config in `apps/frontend/proxy.conf.json`

**Port already in use:**

```bash
# Change port in docker-compose.yml or stop conflicting services
docker-compose ps
docker stop <container-id>
```

### Contributing

See `CLAUDE.md` for architecture and development guidelines.

### License

This project is proprietary and closed-source.

---

**Status:** Initial implementation (Phase 1 MVP) — Debrecen/Hajdú-Bihar edition

## Momap 2.0 — ASP.NET Core foundation

The original `apps/backend` instructions above describe the legacy NestJS application. Momap 2.0 keeps that code as reference and adds a separate .NET 10 modular-monolith foundation under `services/`; no legacy backend migration or database migration is part of Phase 01.

Prerequisites: .NET 10 SDK, Node.js 22+, and Docker Compose. `.env.example` is a placeholder for Compose variables; ASP.NET Core does not load dotenv files automatically. Keep real local credentials in ignored `.env`/user-secrets or environment variables. Use only a local development database:

```bash
cp .env.example .env
# Replace the placeholder MOMAP_DB_PASSWORD in the local, ignored .env file.
docker compose up -d postgis
dotnet restore Momap.sln --locked-mode
dotnet build Momap.sln --no-restore -warnaserror
dotnet test Momap.sln --no-restore
npm ci
npm run build -w apps/frontend
node --test apps/frontend/tests/discovery.test.cjs
dotnet run --project services/Momap.Api
```

The foundation API exposes `/health/live`, `/health/ready` and development-only Swagger at `/swagger`. In Phase 01, readiness confirms process startup only; it does not assert database connectivity. No database migrations or external scraping are enabled. `compose.yaml` starts an isolated PostGIS development service; the older `docker-compose.yml` remains the legacy NestJS stack.
