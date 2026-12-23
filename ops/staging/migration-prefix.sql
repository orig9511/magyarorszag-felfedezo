\set ON_ERROR_STOP on
BEGIN READ ONLY;
SELECT to_regclass('momap_staging."__EFMigrationsHistory"') IS NOT NULL AS has_history
\gset
\if :has_history
SELECT "MigrationId" FROM momap_staging."__EFMigrationsHistory" ORDER BY "MigrationId" COLLATE "C";
\else
DO $gate$
BEGIN
    IF EXISTS (
        SELECT FROM pg_class WHERE relnamespace = 'momap_staging'::regnamespace
            AND relkind IN ('r', 'p', 'S')
    ) THEN
        RAISE EXCEPTION 'The private schema has application objects without migration history';
    END IF;
END
$gate$;
\endif
COMMIT;
