#!/bin/sh

set -e
export PATH="/root/.local/bin:$PATH"
echo "[INFO] Starting backup: $(date)"

DATE=$(date +%Y%m%d_%H%M%S)
FILE="/tmp/appdb_${DATE}.dump.gz"

echo "Backup created: $FILE"

pg_dump -h "$PGHOST" -p "$PGPORT" -U "$PGUSER" -d "$PGDATABASE" | gzip > "$FILE"

echo "Backup created: $FILE"

if [ ! -s "$FILE" ]; then
    echo "Backup file is empty!"
    exit 1
fi

echo "Uploading to Cloudflare R2..."
# AWS CLI authentication is handled via environment variables, so we can directly use the AWS CLI to upload to R2
# R2 Storage is compatible with the S3 API, so we can use the AWS CLI to upload the backup file
echo "Using AWS CLI with endpoint: $R2_ENDPOINT, bucket: $R2_BUCKET, subfolder: $R2_SUBFOLDER"
aws s3 cp "$FILE" "s3://$R2_BUCKET/$R2_SUBFOLDER/appdb_${DATE}.dump.gz" --endpoint-url "$R2_ENDPOINT"

echo "Upload completed"

echo "[INFO] Removing local backup..."
rm -f "$FILE"
echo "[INFO] Removed local backup..."