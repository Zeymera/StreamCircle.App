#!/bin/bash
set -euo pipefail

export PATH="/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin:/root/.local/bin:$PATH"

log() {
    local key="$1"
    echo "[$(date -Iseconds)] $key"
}

log "Starting backup"

CONTAINER=sc_postgres

get_env() {
    local key="$1"
    docker exec "$CONTAINER" printenv "$key" || { log "ERROR: $key not set in container $CONTAINER"; exit 1; }
}

PGUSER=$(get_env POSTGRES_USER)
PGDATABASE=$(get_env POSTGRES_DB)
PGPASSWORD=$(get_env POSTGRES_PASSWORD)

R2_ENDPOINT=$(get_env R2_BACKUP_ENDPOINT)
R2_BUCKET=$(get_env R2_BACKUP_BUCKET)
R2_SUBFOLDER=$(get_env R2_BACKUP_SUBFOLDER)

AWS_ACCESS_KEY_ID=$(get_env R2_BACKUP_ACCESS_KEY_ID)
AWS_SECRET_ACCESS_KEY=$(get_env R2_BACKUP_SECRET_ACCESS_KEY)
export AWS_ACCESS_KEY_ID
export AWS_SECRET_ACCESS_KEY

DATE=$(date +%Y%m%d_%H%M%S)
FILE="/tmp/appdb_${DATE}.dump"

log "Dumping database '$PGDATABASE' to $FILE (via docker exec into $CONTAINER)"

# Postgres only runs INSIDE the sc_postgres container - the host has no
# postgresql-client and doesn't need one. pg_dump runs inside the container,
# where it matches the server version exactly and connects over the local
# unix socket, so the 127.0.0.1:5432 port mapping isn't needed either.
#   -U "$PGUSER"   connect as this Postgres role
#   -d "$PGDATABASE"  database to dump
#   -F c            custom format - compressed and required for pg_restore's
#                    selective/parallel restore (vs plain SQL with -F p)
#   -Z 9            maximum compression level (only applies to -F c/d/t)
docker exec -e PGPASSWORD="$PGPASSWORD" "$CONTAINER" \
    pg_dump -U "$PGUSER" -d "$PGDATABASE" -F c -Z 9 > "$FILE"

if [[ ! -s "$FILE" ]]; then
    log "ERROR: backup file is empty!"
    exit 1
fi

log "Backup created: $FILE ($(du -h "$FILE" | cut -f1))"

log "Uploading to Cloudflare R2 (bucket=$R2_BUCKET, subfolder=$R2_SUBFOLDER)..."
aws s3 cp "$FILE" "s3://$R2_BUCKET/$R2_SUBFOLDER/appdb_${DATE}.dump" --endpoint-url "$R2_ENDPOINT"

log "Upload completed"

rm -f "$FILE"
log "Done"
