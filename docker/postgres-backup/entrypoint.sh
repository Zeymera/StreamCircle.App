#!/bin/sh

set -e

# Generate cron job file with runtime environment variables
cat > /etc/cron.d/backup << EOF
PGHOST=$PGHOST
PGPORT=5432
PGUSER=$PGUSER
PGPASSWORD=$PGPASSWORD
PGDATABASE=$PGDATABASE
R2_ENDPOINT=$R2_ENDPOINT
R2_BUCKET=$R2_BUCKET
R2_SUBFOLDER=$R2_SUBFOLDER
AWS_ACCESS_KEY_ID=$AWS_ACCESS_KEY_ID
AWS_SECRET_ACCESS_KEY=$AWS_SECRET_ACCESS_KEY
AWS_REGION=auto

0 2,10,18 * * * root /backup.sh >> /proc/1/fd/1 2>> /proc/1/fd/2
EOF

# Fix permissions (cron requires specific permissions)
chmod 0644 /etc/cron.d/backup

echo "[INFO] Crontab generated with runtime environment variables"

# Start cron in foreground
exec cron -f
