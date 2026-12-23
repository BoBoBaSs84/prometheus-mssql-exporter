# Changelog

## 4.0.0

Bug-fix and hardening release on top of the C# rewrite. The only breaking change is in configuration: every exporter environment variable now carries the `MSSQL_` prefix.

### Breaking changes

- **All environment variables are prefixed `MSSQL_`:** `ENCRYPT`, `TRUST_SERVER_CERTIFICATE`, `COLLECT_DEFAULT_METRICS`, `CONNECT_TIMEOUT_MS`, `QUERY_TIMEOUT_MS` and `PROBE_ENABLED` become `MSSQL_ENCRYPT`, `MSSQL_TRUST_SERVER_CERTIFICATE`, `MSSQL_COLLECT_DEFAULT_METRICS`, `MSSQL_CONNECT_TIMEOUT_MS`, `MSSQL_QUERY_TIMEOUT_MS` and `MSSQL_PROBE_ENABLED`; `EXPOSE` becomes `MSSQL_EXPOSE_PORT` (not `MSSQL_EXPOSE`). The unprefixed names are no longer read. `Logging__*` is unchanged.
- **Unparseable configuration is fatal:** a bad value exits with code 1 instead of silently falling back to the default, and booleans accept only `true`/`false`/`1`/`0`.
- **SQL Server 2016 or newer is required.** The epoch queries use `DATEDIFF_BIG`.
- **Unset gauges are absent instead of `0`.** Gauges are created with `SuppressInitialValue`, so a failed collector or a SQL NULL no longer exports a `0` sample. Alerts written as `mssql_page_life_expectancy < 300` fired on every failed scrape before; they now need an `absent()` rule of their own.
- **`/metrics` error body matches `/probe`.** On a failed connection `/metrics` returns `mssql_up 0` plus `mssql_scrape_duration_seconds` and HELP/TYPE headers with no samples, where it previously returned a smaller body.

### Fixed

- **Epoch timestamps overflow after 2038-01-19** (#79): `DATEDIFF` returns `int`, so `mssql_instance_local_time`, the backup timestamps and `mssql_agent_job_last_run_timestamp` would stop being reported. Now `DATEDIFF_BIG`.
- **Backup and Agent job timestamps were server local time** (#73): `backup_finish_date` and `msdb.dbo.agent_datetime()` are local; the current UTC offset is now subtracted. A run from before a DST change can still be off by one hour.
- **Buffer manager counters were missing on named instances** (#74): `object_name` is prefixed `MSSQL$<INSTANCE>` there, so the exact `'SQLServer:Buffer Manager'` filter matched nothing. Matched as `'%:Buffer Manager%'` now.
- **`mssql_io_stall` truncated database names** (#75): a `CAST` to `varchar` without a length is `varchar(30)`, so databases sharing their first 30 characters collided under one label. Uses `DB_NAME()` (`nvarchar(128)`).
- **Parallel queries inflated connection counts** (#76): `sys.sysprocesses` has one row per execution context. `mssql_connections` and `mssql_client_connections` now filter on `ecid = 0`.
- **Agent job state read from `msdb.dbo.sysjobservers`** instead of scanning `sysjobhistory`: cheaper, and `last_run_outcome = 5` (unknown) is reported as `-1` like a job that has never run. A job that has never run reports timestamp `0`.
- Log entries built from request input are sanitised (CodeQL "log entries created from user input").
- `Microsoft.Bcl.Cryptography` is pinned to 10.0.16 to resolve the NU1903 advisory (GHSA-jhxf-6qff-p2jg) pulled in transitively; `CentralPackageTransitivePinningEnabled` carries the pin to every project.

### Changed

- **Backup history is aggregated before the join** (#78): `msdb.dbo.backupset` is grouped in a derived table, so it is read once per scrape instead of probed per (database, backup type) pair. Row shape and the `-1`/`0` "never backed up" values are unchanged. The table is still read in full — the README now recommends a scheduled `sp_delete_backuphistory`.
- `ExporterOptions.From`/`ParseBool`/`ParseInt` are replaced by a `BB84.SourceGenerators` `[GenerateEnvironmentVariables("MSSQL")]` reader generated from the property names (#90).
- `/metrics` and `/probe` share one `Endpoints.ScrapeAndWriteAsync` path (#77); `ExportOnlyUpAsync` and `Collectors.Up` are gone, so an error-path fix no longer has to be made twice.
- `Microsoft.Data.SqlClient` 7.1.1 → 8.0.0, `Testcontainers.MsSql` 4.16.0 → 4.17.0, .NET SDK 10.0.100 → 10.0.405.
- Test projects migrated to `MSTest.Sdk` on the Microsoft Testing Platform; CI workflows and Dependabot standardised (grouped weekly updates, TRX reporting).

## 3.0.0

The exporter is rewritten in C# on .NET 10. Metric names, help text, label names and the SQL are unchanged: a Prometheus server cannot tell the two exporters apart, apart from the runtime metrics and the breaking changes below.

### Breaking changes

- **Environment variables renamed:** `SERVER`, `USERNAME`, `PASSWORD` and `PORT` are now `MSSQL_SERVER`, `MSSQL_USER`, `MSSQL_PASSWORD` and `MSSQL_PORT`. The old names are no longer read — Windows always defines `USERNAME`, which would silently authenticate as the wrong user. All other variables keep their names and defaults.
- **`DEBUG` channels replaced by ASP.NET Core log levels:** use `Logging__LogLevel__App=Debug` (categories `App`, `Db`, `Metrics`).
- **Runtime metrics renamed:** `nodejs_*` is now `dotnet_*` (`process_*` stays). Dashboards built on Node.js runtime metrics need updating; no `mssql_*` family is affected.
- **Timeouts are whole seconds:** `CONNECT_TIMEOUT_MS` and `QUERY_TIMEOUT_MS` are rounded up to the next second.

### Changed

- `/metrics` builds a fresh registry on every scrape, so a dropped database or job no longer keeps exporting its last value until restart.
- A client disconnect now cancels the running scrape.
- SQL NULL no longer becomes `0` silently: an unset value leaves the series absent, except where a collector defines an explicit default (backups report `-1` / `0`). NULL label values still render as `"null"`.
- Image based on `dotnet/aspnet:10.0-alpine`; `npm` scripts are replaced by `dotnet` commands, and `dotnet run --project src/MssqlExporter -- --print-metrics` replaces `npm run metrics`.

## 2.1.2

### What's Changed

- Only package non-breaking package updates made.

## 2.1.1

### What's Changed

- Bump node from 22-alpine to 26-alpine by @dependabot[bot] in #24
- Bump actions/checkout from 6 to 7 by @dependabot[bot] in #27
- Bump actions/setup-node from 6 to 7 by @dependabot[bot] in #26
- Bump docker/metadata-action from 5 to 6 by @dependabot[bot] in #25
- fix(docs): update SQL permissions for exporter user in README by @BoBoBaSs84 in #28
- docs(readme): sync metric list and DEBUG channels with code by @BoBoBaSs84 in #29
- feat(e2e): enhance SQL Agent job testing and permissions setup by @BoBoBaSs84 in #30

## 2.1.0

Additive release — no breaking changes, `/metrics` remains backward compatible.

### Added

- ~60 new `mssql_*` metric families: SQL-engine memory (target/total server memory,
  memory grants pending, workspace memory, cache hit ratios), throughput counters
  (compilations, page splits, scans, lock/latch waits), live activity (blocked
  sessions, longest-running request, oldest transaction), top-25 wait statistics,
  transaction-log space + VLF counts, volume free space, per-database backup age and
  properties, suspect pages, a curated `sys.configurations` subset, Always On AG
  health, and SQL Agent job outcomes.
- Scrape-quality metrics: `mssql_scrape_duration_seconds`,
  `mssql_collector_duration_seconds{collector}`, `mssql_collector_success{collector}`.
- `GET /probe?target=host[:port]` — scrape any instance through one exporter, on an
  isolated per-request registry (blackbox-exporter style). `PROBE_ENABLED` toggles it.
- `QUERY_TIMEOUT_MS` (default 30000) — per-collector query timeout; a slow collector
  is abandoned and skipped without failing the scrape. `CONNECT_TIMEOUT_MS` (15000).

### Changed

- `src/metrics.js` split into `src/collectors/*.js` domain modules. Collectors are now
  declarative (`{ name, gauges, query, collect, optional }`) and bound to a registry by
  `buildEntries(registry)`, so `/metrics` and `/probe` share one collector set.
- The e2e test asserts `(required) ⊆ scraped ⊆ declared` — `optional` collectors
  (Always On, Agent) may be absent on a vanilla instance.

### Permissions

- Backup / suspect-page / Agent collectors need `msdb` read (`db_datareader`, and
  `SQLAgentReaderRole` for jobs). See README "Required permissions". Missing grants
  only disable the affected collector.

## 2.0.0

Modernization release. The `/metrics` output is backward compatible; the breaking
changes are in the runtime and tooling.

### Breaking

- Requires Node.js >= 20.12 (was Node 16). Docker image base is now `node:22-alpine`.
- Codebase converted to ES modules.
- `prom-client` upgraded 9 → 15: `mssql_product_version` is now emitted as a real
  number (e.g. `15` for `15.0`) instead of a string — previously it relied on
  loose coercion that newer `prom-client` rejects.
- CI test matrix drops SQL Server 2017 and adds 2019 / 2022 / 2025.

### Added

- `COLLECT_DEFAULT_METRICS` env var (default `true`) — exposes `prom-client`
  default `process_*` / `nodejs_*` metrics.
- `/healthz` liveness endpoint (no database access); used by the image `HEALTHCHECK`.
- `SIGTERM` graceful shutdown (in addition to `SIGINT`).
- Unit test suite (collectors, config, server) plus a Testcontainers-based e2e
  suite that needs no manual setup. Test runner is now Vitest.
- ESLint (flat config), `.env.example`, multi-arch (`amd64` + `arm64`) image builds.

### Changed

- Dependencies bumped to current majors: `express` 4 → 5, `tedious` 14 → 20,
  `debug` 4.3 → 4.4.
- `src/index.js` split into `config.js`, `db.js`, `server.js` and a thin entrypoint.
- npm scripts are now cross-platform (`node --env-file-if-exists`).
- Dockerfile is multi-stage and runs as the non-root `node` user.
- CI replaces the hand-rolled MSSQL service container + backgrounded exporter with
  the Testcontainers e2e suite; publish workflow uses `docker/metadata-action`.

### Fixed

- E2E metric assertion (`expect(array).toBe(array)` could never pass) and implicit
  global leak in the test parser.
- `bigint` columns (returned by `tedious` as strings) are coerced to numbers in
  `db.js`; with `prom-client` 15's stricter `Gauge.set()` this otherwise dropped
  ~10 metrics (`mssql_io_stall`, `mssql_database_filesize`, `mssql_transactions`,
  `mssql_*_memory_kb`, buffer-manager counters, ...).
