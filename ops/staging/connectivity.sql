\set ON_ERROR_STOP on
BEGIN READ ONLY;
DO $gate$
DECLARE
    extension_schema text;
BEGIN
    SELECT n.nspname INTO extension_schema
    FROM pg_extension AS e JOIN pg_namespace AS n ON n.oid = e.extnamespace
    WHERE e.extname = 'postgis' AND e.extversion = '3.3.7';
    IF current_setting('server_version_num')::integer / 10000 <> 17 OR extension_schema IS NULL THEN
        RAISE EXCEPTION 'PostgreSQL 17 and PostGIS 3.3.7 are required';
    END IF;
    IF current_user NOT IN ('momap_staging_migrate', 'momap_staging_runtime')
        OR current_schemas(false)::text[] IS DISTINCT FROM ARRAY['momap_staging', extension_schema] THEN
        RAISE EXCEPTION 'Unexpected login or schema search path';
    END IF;
    IF NOT EXISTS (SELECT FROM pg_stat_ssl WHERE pid = pg_backend_pid() AND ssl) THEN
        RAISE EXCEPTION 'Database backend TLS was not verified';
    END IF;
END
$gate$;
SELECT current_user, current_schema(), PostGIS_Lib_Version();
COMMIT;
