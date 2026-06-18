#!/bin/bash
set -euo pipefail

export PATH="/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin:/root/.local/bin:$PATH"

log() {
    local key="$1"
    echo "[$(date -Iseconds)] $key"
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

[[ $# -eq 2 ]] || usage

BACKUP_FILE="$1"
DBNAME="$2"

CONTAINER=sc_postgres

get_env() {
    local key="$1"
    docker exec "$CONTAINER" printenv "$key" || { log "ERROR: $key not set in container $CONTAINER"; exit 1; }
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

if [[ "$EXISTS" = "1" ]]; then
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
