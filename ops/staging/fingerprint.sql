\set ON_ERROR_STOP on

BEGIN READ ONLY;
SET LOCAL TIME ZONE 'UTC';
SELECT 'momap_staging'::regnamespace::text;
SELECT format(
    'COPY (SELECT %L, (SELECT count(*) FROM momap_staging.%I)) TO STDOUT WITH (FORMAT csv); '
    'COPY (SELECT to_jsonb(t)::text FROM momap_staging.%I AS t '
    'ORDER BY (to_jsonb(t)::text) COLLATE "C") TO STDOUT WITH (FORMAT csv);',
    relname, relname, relname
)
FROM pg_class WHERE relnamespace = 'momap_staging'::regnamespace AND relkind IN ('r', 'p')
ORDER BY relname::text COLLATE "C"
\gexec
SELECT format(
    'COPY (SELECT %L, last_value, is_called FROM momap_staging.%I) TO STDOUT WITH (FORMAT csv);',
    relname, relname
)
FROM pg_class WHERE relnamespace = 'momap_staging'::regnamespace AND relkind = 'S'
ORDER BY relname::text COLLATE "C"
\gexec
COMMIT;
