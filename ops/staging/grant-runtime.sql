\set ON_ERROR_STOP on

BEGIN;
REVOKE ALL ON SCHEMA momap_staging FROM PUBLIC, anon, authenticated, authenticator, service_role;
GRANT USAGE ON SCHEMA momap_staging TO momap_staging_runtime;
REVOKE ALL ON ALL TABLES IN SCHEMA momap_staging FROM PUBLIC, anon, authenticated, authenticator, service_role;
REVOKE ALL ON ALL SEQUENCES IN SCHEMA momap_staging FROM PUBLIC, anon, authenticated, authenticator, service_role;
GRANT SELECT ON ALL TABLES IN SCHEMA momap_staging TO momap_staging_runtime;
GRANT USAGE ON ALL SEQUENCES IN SCHEMA momap_staging TO momap_staging_runtime;
GRANT INSERT ON momap_staging.audit_logs TO momap_staging_runtime;
GRANT INSERT, UPDATE ON momap_staging.admin_sessions TO momap_staging_runtime;
GRANT UPDATE ON momap_staging.users, momap_staging.data_sources TO momap_staging_runtime;
GRANT INSERT, UPDATE, DELETE ON momap_staging.asp_net_user_tokens TO momap_staging_runtime;
COMMIT;
