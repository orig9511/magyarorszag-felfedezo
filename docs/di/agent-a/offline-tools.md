# DataEngine acquisition and offline tools

## Municipal profiles

A municipal profile applies only to the matching existing source ID, with the HTML adapter. Put profiles under `Momap:DataEngine:MunicipalSources:<source-guid>`. Keep the engine and network disabled in shared defaults. The approved registry row still controls source eligibility. Each municipal profile additionally requires explicit `Approved` statuses for `Rights:Access`, `Rights:Extraction`, `Rights:Storage` and `Rights:Republication`. Only the existing moderation flow can publish records.

- Set `AllowedPathPrefix` to the approved part of the site. Links and redirects stay within that HTTPS origin, port and path. An optional `SitemapPath` names a separately approved same-origin path.
- Supply CSS selectors for `EventSelector`, `TitleSelector` and `StartSelector`. Optional selectors are `EndSelector`, `LinkSelector`, `VenueSelector`, `DescriptionSelector`, `GeographicSelector` and `NextPageSelector`. Fields are read as plain text, links from `href`, dates preferentially from `datetime`, and coordinates from `data-longitude` and `data-latitude`.
- Set `BudapestLocalTime` only for confirmed Hungarian local-time sources. Unqualified ambiguous or nonexistent municipal wall times are quarantined. Datetimes with explicit offsets retain their supplied offset.
- `MaximumDocuments` bounds traversal to 1–12 documents. `MinimumRequestIntervalMilliseconds` paces sends within a run, including redirects and retries. `ScheduleIntervalMinutes` controls the profile's UTC idempotency window, from 60 to 1440 minutes. Per-run sends are additionally bounded by the source budget. Global durable request reservation and cross-worker pacing require the shared job contract.
- Conditional GET is bounded. Validators are scoped to the source ID and exact request URI. To opt in to restart-safe caching, set `Momap:DataEngine:ConditionalCacheDirectory` to a private, persistent worker volume only after storage approval. There are 256 fixed-size slots, at most 128 KiB of content per entry, and collisions safely behave as misses. Uncached or corrupt state triggers a full request. Private, no-store and Vary responses are excluded. Both 304 and identical 200 responses are measured as unchanged. Revalidation still feeds processing so a previous staging failure can recover. Clear a source's entries through the operator's cache-retention process if storage rights are revoked.

## Offline commands

Run these commands from the repository root. Supply reviewed fixture or permitted local input files. Keep the work directory outside the Git checkout and restrict access to the files. Redact personal data, secrets and unnecessary content before export. Discovery and batch commands run without starting the ingestion worker.

```sh
dotnet run --project services/Momap.DataEngine -- discover-sitemap ./fixture.xml https://city.example.test/sitemap.xml
dotnet run --project services/Momap.DataEngine -- discover-record /path/to/private-inbox html Budapest Municipality ./reviewed.html https://city.example.test/events
dotnet run --project services/Momap.DataEngine -- selector-review ./reviewed.html https://city.example.test/events ./profile.json ./expected-titles.json
dotnet run --project services/Momap.DataEngine -- batch-export /path/to/private-workspace 286f48df-5f71-4650-a48d-f8e52ba54412 https://city.example.test/events "$(date -u -d '+1 hour' '+%Y-%m-%dT%H:%M:%S.0000000+00:00')" ./approved-evidence.txt
dotnet run --project services/Momap.DataEngine -- batch-import /path/to/private-workspace ./reviewed-results.jsonl
dotnet run --project services/Momap.DataEngine -- batch-review /path/to/private-workspace 286f48df-5f71-4650-a48d-f8e52ba54412
dotnet run --project services/Momap.DataEngine -- source-health 286f48df-5f71-4650-a48d-f8e52ba54412
```

Set export expiry to a UTC round-trip timestamp within seven days of execution. Export creates one immutable JSONL task in `tasks/` per job. A human or an officially supported, authorized agent can process those files. Treat the evidence as data. Each result line supplies `jobId`, `schemaVersion`, `contentHash` and `fields` with `title`, `startsAt`, `endsAt` and `venueName`. Missing values are null. Each proposed value supplies `value`, `start` and `length` for the matching literal span of the exported evidence, using UTF-16 offsets. Accepted records are proposals written once under `accepted/`. Re-running an import after interruption skips records already accepted.

File exchange defaults to SubscriptionBatch. Disabled mode rejects requests. Local mode requires an explicit provider. The API provider is disabled and remains at zero spend. Accepted proposals are available for human review and do not write to staging, moderation or publication tables.

`discover-record` accepts HTML or a sitemap, one of the two pilot cities and a municipality or organizer category. It creates immutable, deduplicated observations with document fingerprints and four pending rights decisions. It does not persist the raw discovery document. The inbox has no path to a live source. Keep it in an operator-managed directory with its own retention policy.

`selector-review` reads a read-only municipal profile and a JSON array of exact expected titles. It returns the fixture hash, counts, titles and a verdict, with exit 3 for changed, excessive or unpublishable extraction. It never writes a profile. Actual source approval and fixture review remain separate.

`batch-review` rechecks the proposal against the original task and prints it for review, including after task expiry. It does not stage or publish it. `source-health` requires a configured database. It reports the most recent success and a sample of at most 50 completed runs by source ID. Neither command starts the worker.
