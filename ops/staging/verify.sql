\set ON_ERROR_STOP on

BEGIN READ ONLY;
DO $verify$
DECLARE
    expected_migrations constant text[] := ARRAY[
        '20261221145601_InitialDatabase',
        '20261221145950_RequireApprovedSources',
        '20261221161258_AddIngestionIdempotencyConstraints',
        '20261221162425_Phase05QualityPublication',
        '20261221163439_AllowStaleOccurrenceLifecycle',
        '20261221205729_Phase02AdministrativeImportHistory',
        '20261222205920_RestoreIdentityAndAdminSessions'
    ];
    expected_tables constant text[] := ARRAY[
        '__EFMigrationsHistory', 'ad_placements', 'admin_sessions', 'administrative_import_runs',
        'asp_net_role_claims', 'asp_net_roles', 'asp_net_user_claims', 'asp_net_user_logins',
        'asp_net_user_roles', 'asp_net_user_tokens', 'audit_logs', 'counties', 'data_sources',
        'event_occurrences', 'event_sources', 'events', 'guide_places', 'guides', 'memberships',
        'organizations', 'poi_sources', 'pois', 'raw_imports', 'review_queue', 'scrape_runs',
        'settlements', 'snapshot_items', 'snapshot_versions', 'staging_records', 'users'
    ];
    actual_tables text[];
    blocked_role text;
BEGIN
    IF current_setting('server_version_num')::integer / 10000 <> 17
        OR NOT EXISTS (SELECT FROM pg_extension WHERE extname = 'postgis' AND extversion = '3.3.7') THEN
        RAISE EXCEPTION 'This gate requires PostgreSQL 17 and PostGIS 3.3.7';
    END IF;
    IF (SELECT array_agg("MigrationId"::text ORDER BY "MigrationId")
        FROM momap_staging."__EFMigrationsHistory") IS DISTINCT FROM expected_migrations THEN
        RAISE EXCEPTION 'Unexpected migration history in momap_staging';
    END IF;
    SELECT array_agg(relname::text) INTO actual_tables
    FROM pg_class WHERE relnamespace = 'momap_staging'::regnamespace AND relkind IN ('r', 'p');
    IF NOT (expected_tables <@ actual_tables AND actual_tables <@ expected_tables) THEN
        RAISE EXCEPTION 'Unexpected application table inventory in momap_staging';
    END IF;
    IF EXISTS (
        SELECT FROM pg_class AS app
        JOIN pg_class AS duplicate ON duplicate.relname = app.relname
        WHERE app.relnamespace = 'momap_staging'::regnamespace
            AND duplicate.relnamespace = 'public'::regnamespace AND app.relkind IN ('r', 'p')
    ) THEN
        RAISE EXCEPTION 'An application table or migration history is duplicated in public';
    END IF;
    IF EXISTS (
        SELECT FROM pg_class
        WHERE relnamespace = 'momap_staging'::regnamespace AND relkind IN ('r', 'p')
            AND relowner <> 'momap_staging_migrate'::regrole
    ) THEN
        RAISE EXCEPTION 'An application table is outside migration role ownership';
    END IF;
    FOREACH blocked_role IN ARRAY ARRAY['anon', 'authenticated', 'authenticator', 'service_role'] LOOP
        IF has_schema_privilege(blocked_role, 'momap_staging', 'USAGE,CREATE') OR EXISTS (
            SELECT FROM pg_class
            WHERE relnamespace = 'momap_staging'::regnamespace AND relkind IN ('r', 'p')
                AND has_table_privilege(blocked_role, oid, 'SELECT,INSERT,UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER')
        ) THEN
            RAISE EXCEPTION 'Unexpected application access for role %', blocked_role;
        END IF;
    END LOOP;
    IF has_schema_privilege('momap_staging_runtime', 'momap_staging', 'CREATE') OR
        pg_has_role('momap_staging_runtime', 'momap_staging_migrate', 'MEMBER') OR
        has_table_privilege('momap_staging_runtime', 'momap_staging."__EFMigrationsHistory"', 'INSERT,UPDATE,DELETE,TRUNCATE') THEN
        RAISE EXCEPTION 'Runtime can change schema or migration history';
    END IF;
END
$verify$;

SELECT n.nspname AS postgis_schema
FROM pg_extension AS e JOIN pg_namespace AS n ON n.oid = e.extnamespace
WHERE e.extname = 'postgis'
\gset
SET LOCAL search_path TO momap_staging, :"postgis_schema";
SELECT current_database(), current_setting('server_version'), current_schema(), PostGIS_Lib_Version(),
    round(ST_X(ST_Transform(ST_SetSRID(ST_MakePoint(650000, 200000), 23700), 4326))::numeric, 6) AS eov_longitude;
SELECT table_name FROM information_schema.tables
WHERE table_schema = 'momap_staging' ORDER BY table_name;
COMMIT;
