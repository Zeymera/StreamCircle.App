Restoring the StreamCircle Postgres database from an R2 backup.

Backups are pg_dump custom-format dumps (-F c -Z 9), uploaded by
postgres_backup.sh to:
  s3://$R2_BACKUP_BUCKET/$R2_BACKUP_SUBFOLDER/appdb_YYYYMMDD_HHMMSS.dump

Like the backup script, restore tooling (pg_restore, createdb, dropdb, psql)
runs INSIDE the sc_postgres container via `docker exec` - the host has no
Postgres install and doesn't need one.

------------------------------------------------------------------------------
Quick usage example
------------------------------------------------------------------------------

  sudo /usr/local/bin/postgres_restore.sh <backup_file_name> <database_name>

Example:
  sudo /usr/local/bin/postgres_restore.sh appdb_20260614_020000.dump streamcircle_restore_test

- <backup_file_name>: the .dump file's name in the R2 backup bucket (list
  available backups with `aws s3 ls ...`, shown in section 0 below).
- <database_name>: the database to restore into.
    - Doesn't exist yet -> created and restored into directly.
    - Already exists    -> left untouched; restored into
      "<database_name>_restore_<timestamp>" instead.

See section 0 for how to install the script, and section 1+ for the
equivalent manual steps if you'd rather not use it.

------------------------------------------------------------------------------
0. Automated restore script (recommended)
------------------------------------------------------------------------------

postgres_restore.sh downloads a named backup from R2 and restores it into a
database on the running sc_postgres container.

- If the target database does NOT exist, it is created and the dump is
  restored into it directly.
- If the target database ALREADY exists, it is left untouched - the dump is
  instead restored into a new database named
  "<database_name>_restore_<timestamp>", so nothing is ever overwritten.

Create /usr/local/bin/postgres_restore.sh with the content below, then make
it executable:
  sudo nano /usr/local/bin/postgres_restore.sh

```bash
#!/bin/bash
    set -euo pipefail

    export PATH="/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin:/root/.local/bin:$PATH"

    log() {
        echo "[$(date -Iseconds)] $1"
    }

    usage() {
        echo "Usage: $0 <backup_file_name> <database_name>"
        echo
        echo "  backup_file_name  Name of the .dump file in the R2 backup bucket"
        echo "                    (e.g. appdb_20260614_020000.dump)"
        echo "  database_name     Target database to restore into."
        echo "                     - If it does NOT exist, it is created and the"
        echo "                       dump is restored into it directly."
        echo "                     - If it ALREADY exists, it is left untouched and"
        echo "                       the dump is restored into a new database"
        echo "                       named '<database_name>_restore_<timestamp>'"
        echo "                       instead, so nothing is overwritten."
        exit 1
    }

    [ $# -eq 2 ] || usage

    BACKUP_FILE="$1"
    DBNAME="$2"

    CONTAINER=sc_postgres

    get_env() {
        docker exec "$CONTAINER" printenv "$1" || { log "ERROR: $1 not set in container $CONTAINER"; exit 1; }
    }

    PGUSER=$(get_env POSTGRES_USER)
    PGPASSWORD=$(get_env POSTGRES_PASSWORD)

    R2_ENDPOINT=$(get_env R2_BACKUP_ENDPOINT)
    R2_BUCKET=$(get_env R2_BACKUP_BUCKET)
    R2_SUBFOLDER=$(get_env R2_BACKUP_SUBFOLDER)

    AWS_ACCESS_KEY_ID=$(get_env R2_BACKUP_ACCESS_KEY_ID)
    AWS_SECRET_ACCESS_KEY=$(get_env R2_BACKUP_SECRET_ACCESS_KEY)
    export AWS_ACCESS_KEY_ID
    export AWS_SECRET_ACCESS_KEY

    LOCAL_FILE="/tmp/$BACKUP_FILE"
    CONTAINER_FILE="/tmp/$BACKUP_FILE"

    log "Downloading s3://$R2_BUCKET/$R2_SUBFOLDER/$BACKUP_FILE from R2..."
    aws s3 cp "s3://$R2_BUCKET/$R2_SUBFOLDER/$BACKUP_FILE" "$LOCAL_FILE" --endpoint-url "$R2_ENDPOINT"

    log "Copying dump into $CONTAINER:$CONTAINER_FILE..."
    docker cp "$LOCAL_FILE" "$CONTAINER:$CONTAINER_FILE"

    # Check whether the target database already exists
    EXISTS=$(docker exec -e PGPASSWORD="$PGPASSWORD" "$CONTAINER" \
        psql -U "$PGUSER" -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='$DBNAME'")

    if [ "$EXISTS" = "1" ]; then
        TARGET_DB="${DBNAME}_restore_$(date +%Y%m%d_%H%M%S)"
        log "Database '$DBNAME' already exists - restoring into new database '$TARGET_DB' instead of overwriting it."
    else
        TARGET_DB="$DBNAME"
        log "Database '$DBNAME' does not exist - creating it for the restore."
    fi

    log "Creating database '$TARGET_DB'..."
    docker exec -e PGPASSWORD="$PGPASSWORD" "$CONTAINER" createdb -U "$PGUSER" "$TARGET_DB"

    log "Restoring '$CONTAINER_FILE' into '$TARGET_DB'..."
    # --no-owner --role="$PGUSER": ignore ownership from the dump and assign all
    # restored objects to $PGUSER, since the role names in the dump may not match
    # (or may not have CREATEROLE rights) on this server.
    docker exec -e PGPASSWORD="$PGPASSWORD" "$CONTAINER" \
    pg_restore -U "$PGUSER" -d "$TARGET_DB" --no-owner --role="$PGUSER" -v "$CONTAINER_FILE"

    log "Cleaning up temporary files..."
    rm -f "$LOCAL_FILE"
    docker exec "$CONTAINER" rm -f "$CONTAINER_FILE"

    log "Done. Restored '$BACKUP_FILE' into database '$TARGET_DB'."
```

Save the file (in nano: Ctrl+O, Enter, Ctrl+X), then make it executable:
```
    sudo chmod +x /usr/local/bin/postgres_restore.sh
```

Usage - list available backups, then restore one:
```bash
    R2_ENDPOINT=$(docker exec sc_postgres printenv R2_BACKUP_ENDPOINT)
    R2_BUCKET=$(docker exec sc_postgres printenv R2_BACKUP_BUCKET)
    R2_SUBFOLDER=$(docker exec sc_postgres printenv R2_BACKUP_SUBFOLDER)
    export AWS_ACCESS_KEY_ID=$(docker exec sc_postgres printenv R2_BACKUP_ACCESS_KEY_ID)
    export AWS_SECRET_ACCESS_KEY=$(docker exec sc_postgres printenv R2_BACKUP_SECRET_ACCESS_KEY)
    aws s3 ls "s3://$R2_BUCKET/$R2_SUBFOLDER/" --endpoint-url "$R2_ENDPOINT"

    # Restore appdb_20260614_020000.dump into a database called "streamcircle_restore_test"
    sudo /usr/local/bin/postgres_restore.sh appdb_20260614_020000.dump streamcircle_restore_test
```

If "streamcircle_restore_test" doesn't exist yet, it's created and restored
into directly. If it already exists, the script instead creates and restores
into "streamcircle_restore_test_restore_<timestamp>" and leaves the existing
database untouched. Either way, the resulting database name is printed at the
end - spot-check it, e.g.:
```bash
docker exec -e PGPASSWORD="$(docker exec sc_postgres printenv POSTGRES_PASSWORD)" sc_postgres \
  psql -U sc_user -d <resulting_db_name> -c 'SELECT count(*) FROM "Users";'
```

Drop it again once you're done inspecting it:
```bash
docker exec -e PGPASSWORD="$(docker exec sc_postgres printenv POSTGRES_PASSWORD)" sc_postgres \
  dropdb -U sc_user <resulting_db_name>
```

------------------------------------------------------------------------------
1. Manual download (if not using the script)
------------------------------------------------------------------------------

R2_ENDPOINT=$(docker exec sc_postgres printenv R2_BACKUP_ENDPOINT)
R2_BUCKET=$(docker exec sc_postgres printenv R2_BACKUP_BUCKET)
R2_SUBFOLDER=$(docker exec sc_postgres printenv R2_BACKUP_SUBFOLDER)
export AWS_ACCESS_KEY_ID=$(docker exec sc_postgres printenv R2_BACKUP_ACCESS_KEY_ID)
export AWS_SECRET_ACCESS_KEY=$(docker exec sc_postgres printenv R2_BACKUP_SECRET_ACCESS_KEY)

# List available backups
aws s3 ls "s3://$R2_BUCKET/$R2_SUBFOLDER/" --endpoint-url "$R2_ENDPOINT"

# Download the one you want to restore onto the host
aws s3 cp "s3://$R2_BUCKET/$R2_SUBFOLDER/appdb_20260614_020000.dump" /tmp/restore.dump \
  --endpoint-url "$R2_ENDPOINT"

# Copy it from the host into the sc_postgres container
docker cp /tmp/restore.dump sc_postgres:/tmp/restore.dump

------------------------------------------------------------------------------
2. (Recommended) Dry-run restore into a scratch database first
------------------------------------------------------------------------------

This verifies the dump is valid and restorable without touching the live data.
All commands run inside the sc_postgres container via docker exec.
```
    PGUSER=$(docker exec sc_postgres printenv POSTGRES_USER)
    export PGPASSWORD=$(docker exec sc_postgres printenv POSTGRES_PASSWORD)

    docker exec -e PGPASSWORD sc_postgres createdb -U $PGUSER streamcircle_restore_test

    docker exec -e PGPASSWORD sc_postgres pg_restore -U $PGUSER -d streamcircle_restore_test \
    --no-owner --role=$PGUSER -v /tmp/restore.dump

    # Spot-check, e.g.:
    docker exec -e PGPASSWORD sc_postgres psql -U $PGUSER -d streamcircle_restore_test \
    -c 'SELECT count(*) FROM "Users";'

    # Clean up the scratch database when done
    docker exec -e PGPASSWORD sc_postgres dropdb -U $PGUSER streamcircle_restore_test
```
------------------------------------------------------------------------------
3. Restore into the live database (DESTRUCTIVE)
------------------------------------------------------------------------------

This drops and recreates every object in the target database before
restoring, overwriting all current data. Make sure you really want this.

# Stop the API so nothing writes to the database during restore

```Bash
    cd /opt/streamcircle
    docker compose stop webapi webapp gateway
```

# --clean drops existing objects first; --if-exists avoids errors for objects
# that don't exist yet (e.g. on a fresh database)
```Bash
    docker exec -e PGPASSWORD sc_postgres pg_restore -U $PGUSER -d streamcircle \
        --clean --if-exists --no-owner --role=$PGUSER -v /tmp/restore.dump

    # Bring the app back up
    docker compose start webapi webapp gateway
```
------------------------------------------------------------------------------
4. Clean up
------------------------------------------------------------------------------
```
    rm -f /tmp/restore.dump
    docker exec sc_postgres rm -f /tmp/restore.dump
```
