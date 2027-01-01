# Postgres

StreamCircle does not deploy, back up or restore Postgres; the shared Infra repo owns it (`infra-postgres:5432` on the `infra-net` network).
The first step of the deploy workflow (`Create application database, users and permissions`) connects as `POSTGRES_USER` / `POSTGRES_PASSWORD` to the Postgres container named by `POSTGRES_HOST` and runs `Postgres/provision-app-database.sh` inside it (`docker exec -i ... bash -s`, so `psql` is the server's own version; the container needs `bash`, i.e. a Debian-based image). It creates/updates, idempotently:

| Role | Purpose | Rights |
|---|---|---|
| `APP_DATABASE_MIGRATOR_USER` | EF migrations | owns the database and every application schema (`public`, `audits`, ...) with the tables in them, so migrations can create new tables and alter existing ones; DML + DDL |
| `APP_DATABASE_USER` | running app | CONNECT, and in every application schema (`public`, `audits`, ...): USAGE on the schema, SELECT/INSERT/UPDATE/DELETE on tables, USAGE/SELECT/UPDATE on sequences. Schemas, tables and sequences the migrator creates later get the same rights through `ALTER DEFAULT PRIVILEGES` (EF creates `audits` in the first migration, which runs after the script) |

Both are `NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION`. Existing objects owned by an older role move to the migrator.

## Isolation
`CONNECT` is revoked from `PUBLIC` on every other database; every other non-superuser login role that could connect at that moment gets an explicit `CONNECT` first, so other apps keep working. Trade-off: a login role created later on that server needs an explicit `GRANT CONNECT` (or to own its database), and a database created later is open to `PUBLIC` again until the next StreamCircle deploy. A stricter alternative is a `pg_hba.conf` reject rule owned by Infra.

## Configuration
Variables: `POSTGRES_HOST` (the Postgres container name, also the host the app connects to; default `infra-postgres`), `APP_DATABASE_NAME`, `APP_DATABASE_USER`, `APP_DATABASE_MIGRATOR_USER`. Secrets: `APP_DATABASE_USER_PASSWORD`, `APP_DATABASE_MIGRATOR_USER_PASSWORD`, plus org-level `POSTGRES_USER`, `POSTGRES_PASSWORD`. Passwords should not contain `;` (connection-string separator) or a space followed by `#` (a comment in the Compose `.env`). A `$` is fine: the deploy doubles it in `.env`.
