# Postgres

StreamCircle no longer deploys, backs up or restores Postgres. The shared Infra repo owns Postgres, RabbitMQ and backups of all databases to R2.
This app connects to `infra-postgres:5432` over the external `infra-net` network.

One-time setup on the shared Postgres (run as the Infra superuser):

```sql
CREATE ROLE sc_user WITH LOGIN PASSWORD '<value of the POSTGRES_PASSWORD secret used by this repo>';
CREATE DATABASE streamcircle OWNER sc_user;
```
