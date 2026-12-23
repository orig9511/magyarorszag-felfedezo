\set ON_ERROR_STOP on

BEGIN;
SELECT n.nspname AS postgis_schema
FROM pg_extension AS e
JOIN pg_namespace AS n ON n.oid = e.extnamespace
WHERE e.extname = 'postgis' AND e.extversion = '3.3.7'
  AND current_setting('server_version_num')::integer / 10000 = 17
\gset

CREATE ROLE momap_staging_migrate NOLOGIN NOINHERIT NOBYPASSRLS;
CREATE ROLE momap_staging_runtime NOLOGIN NOINHERIT NOBYPASSRLS;
GRANT momap_staging_migrate TO CURRENT_USER WITH SET TRUE;
CREATE SCHEMA momap_staging AUTHORIZATION momap_staging_migrate;

GRANT CONNECT ON DATABASE :"DBNAME" TO momap_staging_migrate, momap_staging_runtime;
GRANT USAGE ON SCHEMA :"postgis_schema" TO momap_staging_migrate, momap_staging_runtime;
REVOKE ALL ON SCHEMA momap_staging FROM PUBLIC, anon, authenticated, authenticator, service_role;
GRANT USAGE ON SCHEMA momap_staging TO momap_staging_runtime;

ALTER ROLE momap_staging_migrate IN DATABASE :"DBNAME" SET search_path TO momap_staging, :"postgis_schema";
ALTER ROLE momap_staging_runtime IN DATABASE :"DBNAME" SET search_path TO momap_staging, :"postgis_schema";
COMMIT;
