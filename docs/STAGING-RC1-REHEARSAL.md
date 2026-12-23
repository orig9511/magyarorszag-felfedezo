# RC1 deployment rehearsal evidence

The application baseline was `8f9eebe2ff69bd638cb8d76fe98d9b62e850bcf0`. The rehearsal used loopback-only disposable databases on PostgreSQL 17.12 with PostGIS 3.3.7 in `extensions`. It used no Supabase, Cloudflare or FORPSI credentials. The follow-up reran the checks after fixing the source candidate inbox race exposed by the baseline test.

## Exact-version setup

Downloaded the official OSGeo `postgis-3.3.7.tar.gz`, SHA-256 `50724a0dde49adc253e59e024d8b18fef6be4e85341943c6d5e1e1b974e43fce`. Built the unmodified source against the Debian PostgreSQL 17.12 server development headers in a workspace sysroot. The build used GEOS 3.13.1 and PROJ 9.6.0. Only core PostGIS was used. No raster, topology, or SFCGAL capability was required for the application.

```bash
./configure --with-pgconfig="$PG17_PG_CONFIG" --with-projdir="$PROJ_PREFIX" \
  --with-jsondir="$JSONC_PREFIX" --without-raster --without-topology \
  --without-sfcgal --without-protobuf --without-address-standardizer --disable-nls
make -j3 with_llvm=no
make install with_llvm=no
```

In each disposable database a privileged fixture account ran `CREATE SCHEMA extensions; CREATE EXTENSION postgis WITH SCHEMA extensions VERSION '3.3.7';`. A separate non-superuser migration login ran EF with `Search Path=momap_staging,extensions`. To reproduce with a provider-managed disposable copy, use that provider's extension installation and role-management flow, then run the checks below. [Official release archive](https://download.osgeo.org/postgis/source/postgis-3.3.7.tar.gz)

## Observed results

| Check | Result |
| --- | --- |
| `ops/staging/bootstrap.sql`, with synthetic Supabase web-role names | **PASS**, exit 0. Created separate migration/runtime roles and private schema. |
| EF `database update 20261221205729_Phase02AdministrativeImportHistory`, then final `database update` | **PASS**, both exit 0. Added one synthetic legacy user and county between steps. Identity preserved the user UUID, backfilled its normalized username, and kept MFA unenrolled. |
| `grant-runtime.sql` and `verify.sql` | **PASS**, exit 0. All seven ordered EF entries and 30 expected relations under `momap_staging`. No app relations in `public`. Web-facing roles had no private schema access. Runtime could read history and was denied CREATE. |
| Exact PostGIS types and spatial queries | **PASS**. Geometry constraints, a restored API geography read, and EOV SRID 23700 to WGS84 SRID 4326. Transformed longitude `19.047452`. The integration suite also exercised fresh migrations, viewport and fixture event lifecycle. |
| `pg_dump -Fc -n momap_staging \| age`, checksum, `age -d \| pg_restore --exit-on-error --single-transaction --no-owner --no-acl`, regrant, verify and `cmp` | **PASS**, exit 0. Restored a separate database. All table row representations and sequence states matched. Follow-up source and restore fingerprint: `8af1ffaab7d744df9332de9a4c0ce95bacfd8d0e046585b2e85ce020c1451676`. |
| Restored API with restricted runtime login through Nginx 1.26.3 | **PASS**, exit 0. Readiness and synthetic county geometry succeeded with certificate-verified PostgreSQL TLS, using the disposable CA. Admin preflight admitted exactly the admin origin, public origin yielded no admin CORS grant, and CSRF cookie was Secure/Lax. Missing CSRF returned 400, an unknown account with valid CSRF returned 401, and anonymous admin session returned 401. The audit recorded the trusted synthetic Cloudflare client address instead of the supplied forwarded address. |
| First-admin CLI and restricted runtime Identity checks | **PASS** on the follow-up. Interactive provisioning used the migration login on the restored database. The API used the runtime login for password-only denial, MFA enrollment, TOTP sign-in, authorized session, and logout. The baseline provisioning command exited 78 because its Identity host lacked Data Protection registration. |
| Follow-up locked restore, warnings-as-errors build, format verification, transitive NuGet advisory scan | **PASS**, exit 0, zero build warnings and no advisory findings. |
| Follow-up targeted offline concurrency tests | **PASS**, 15 tests, exit 0. Candidate inbox and SubscriptionBatch each exercise concurrent writes to the same destination. |
| Follow-up `dotnet test Momap.sln --no-build --no-restore -m:1` | **PASS**, exit 0, 62 unit, 42 exact-version PostGIS integration, and 8 contract tests. |
| Owner's Supabase topology, tunnel, Access aliases, browser login, backups and VPS rollout | **NOT_RUN**. Require owner access, approval and the actual environment. |

Baseline exact-version database, proxy, integration and contract checks passed. Its unit suite reproduced one release-blocking candidate-inbox failure: two concurrent writers could report four successful observations where three unique observations existed. The isolated follow-up applies the existing atomic publication primitive to this inbox and leaves the application migrations and Compose environment intact.

The encrypted test archive contained synthetic rows only. Its temporary private recovery key was removed on cleanup. The check confirms a restore mechanism for the app schema. It does not substitute for the owner's provider backup, encrypted Data Protection volume backup, or verification against a restored copy of the actual target.
