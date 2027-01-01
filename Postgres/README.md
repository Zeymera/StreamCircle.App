# Postgres

StreamCircle does not deploy, back up or restore Postgres; the shared Infra repo owns it (`infra-postgres:5432` on the `infra-net` network).
The deploy workflow (`Provision application database` step, `Postgres/provision-app-database.sh`) creates/updates, idempotently:

| Role | Purpose | Rights |
|---|---|---|
| `APP_DATABASE_MIGRATOR_USER` | EF migrations | owns the database and schema `public`; DML + DDL |
| `APP_DATABASE_USER` | running app | CONNECT, USAGE on schema, SELECT/INSERT/UPDATE/DELETE on tables, USAGE/SELECT/UPDATE on sequences (also for future migrator-created objects via `ALTER DEFAULT PRIVILEGES`) |

Both are `NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION`. Existing objects owned by an older role move to the migrator.

## Isolation
`CONNECT` is revoked from `PUBLIC` on every other database; every other non-superuser login role that could connect at that moment gets an explicit `CONNECT` first, so other apps keep working. Trade-off: a login role created later on that server needs an explicit `GRANT CONNECT` (or to own its database), and a database created later is open to `PUBLIC` again until the next StreamCircle deploy. A stricter alternative is a `pg_hba.conf` reject rule owned by Infra.

## Configuration
Variables: `APP_DATABASE_NAME`, `APP_DATABASE_USER`, `APP_DATABASE_MIGRATOR_USER`. Secrets: `APP_DATABASE_USER_PASSWORD`, `APP_DATABASE_MIGRATOR_USER_PASSWORD`, plus org-level `POSTGRES_USER`, `POSTGRES_PASSWORD`. Passwords should not contain `;` (connection-string separator).
