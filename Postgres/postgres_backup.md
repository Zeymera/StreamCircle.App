Postgres backup runs on the host Linux Ubuntu server, but the Postgres
server itself only exists INSIDE the sc_postgres Docker container - the
host has no Postgres install. pg_dump therefore also runs inside that
container (via `docker exec`), where it matches the server version exactly
and connects over the local unix socket. No host-side postgresql-client and
no use of the 127.0.0.1:5432 port mapping is needed.

1. Confirm the sc_postgres container is running and already has pg_dump and
   the R2 backup settings configured (these come from docker-compose.yml /
   deploy.yml and are baked in at deploy time - nothing to install here):
   ```bash
   docker ps --filter name=sc_postgres
   docker exec sc_postgres pg_dump --version
   docker exec sc_postgres printenv | grep -E 'POSTGRES_|R2_BACKUP_'
   ```
   You should see POSTGRES_USER, POSTGRES_DB, POSTGRES_PASSWORD,
   R2_BACKUP_BUCKET, R2_BACKUP_ENDPOINT, R2_BACKUP_SUBFOLDER,
   R2_BACKUP_ACCESS_KEY_ID and R2_BACKUP_SECRET_ACCESS_KEY. If any are
   missing, set them via the Prd GitHub environment vars/secrets and
   redeploy.

2. Install the AWS CLI on the host if not already installed (only thing the
   host itself needs - used to upload backups to Cloudflare R2):
   ```bash
   sudo apt-get update
   sudo apt-get install -y python3-pip
   python3 -m pip install --user awscli
   ```
   This installs `aws` into `~/.local/bin` (i.e. `/root/.local/bin` when run
   as root), which is why the script's PATH includes that directory.

3. Create a backup log directory if it doesn't exist:
   ```bash
   sudo mkdir -p /opt/postgres-backups
   ```

4. Create /usr/local/bin/postgres_backup.sh with the following content:
     sudo nano /usr/local/bin/postgres_backup.sh

   It reads the DB credentials and R2 settings directly from the running
   sc_postgres container's environment via `docker exec ... printenv`, then
   runs pg_dump itself INSIDE that container via `docker exec`, so no
   arguments need to be passed in and nothing Postgres-related needs to be
   installed on the host.

   ```bash
   #!/bin/bash
   set -euo pipefail

   export PATH="/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin:/root/.local/bin:$PATH"

   log() {
       echo "[$(date -Iseconds)] $1"
   }

   log "Starting backup"

   CONTAINER=sc_postgres

   get_env() {
       docker exec "$CONTAINER" printenv "$1" || { log "ERROR: $1 not set in container $CONTAINER"; exit 1; }
   }

   PGUSER=$(get_env POSTGRES_USER)
   PGDATABASE=$(get_env POSTGRES_DB)
   PGPASSWORD=$(get_env POSTGRES_PASSWORD)

   R2_ENDPOINT=$(get_env R2_BACKUP_ENDPOINT)
   R2_BUCKET=$(get_env R2_BACKUP_BUCKET)
   R2_SUBFOLDER=$(get_env R2_BACKUP_SUBFOLDER)

   AWS_ACCESS_KEY_ID=$(get_env R2_BACKUP_ACCESS_KEY_ID)
   AWS_SECRET_ACCESS_KEY=$(get_env R2_BACKUP_SECRET_ACCESS_KEY)
   export AWS_ACCESS_KEY_ID  # export AWS_ACCESS_KEY_ID as env var so aws cli can use it
   export AWS_SECRET_ACCESS_KEY # export AWS_ACCESS_KEY_ID as env var so aws cli can use it

   DATE=$(date +%Y%m%d_%H%M%S)
   FILE="/tmp/appdb_${DATE}.dump"

   log "Dumping database '$PGDATABASE' to $FILE (via docker exec into $CONTAINER)"

   # Postgres only runs INSIDE the sc_postgres container - the host has no
   # postgresql-client and doesn't need one. pg_dump runs inside the
   # container, where it matches the server version exactly and connects
   # over the local unix socket, so the 127.0.0.1:5432 port mapping isn't
   # needed either.
   #   -U "$PGUSER"      connect as this Postgres role
   #   -d "$PGDATABASE"  database to dump
   #   -F c              custom format - compressed and required for
   #                      pg_restore's selective/parallel restore (vs plain
   #                      SQL with -F p)
   #   -Z 9              maximum compression level (only applies to -F c/d/t)
   docker exec -e PGPASSWORD="$PGPASSWORD" "$CONTAINER" \
       pg_dump -U "$PGUSER" -d "$PGDATABASE" -F c -Z 9 > "$FILE"

   if [ ! -s "$FILE" ]; then
       log "ERROR: backup file is empty!"
       exit 1
   fi

   log "Backup created: $FILE ($(du -h "$FILE" | cut -f1))"

   log "Uploading to Cloudflare R2 (bucket=$R2_BUCKET, subfolder=$R2_SUBFOLDER)..."
   aws s3 cp "$FILE" "s3://$R2_BUCKET/$R2_SUBFOLDER/appdb_${DATE}.dump" --endpoint-url "$R2_ENDPOINT"

   log "Upload completed"

   rm -f "$FILE"
   log "Done"
   ```

   Save the file (in nano: Ctrl+O, Enter, Ctrl+X), then make it executable:
   ```Bash
     sudo chmod +x /usr/local/bin/postgres_backup.sh
   ```

   Notes on why it's written the way it is:
   - pg_dump runs via `docker exec` INSIDE the sc_postgres container, not on
     the host. The container has the exact matching server version and
     connects over its local unix socket, so it needs neither a host-side
     postgresql-client install nor the 127.0.0.1:5432 published port.
     `docker exec ... > "$FILE"` streams pg_dump's stdout straight to a file
     on the host.
   - PGPASSWORD is passed into the container via `docker exec -e` so pg_dump
     authenticates correctly regardless of the container's pg_hba.conf.
   - pg_dump uses custom format (-F c -Z 9), which is self-compressed and
     whose exit code directly reflects success/failure - avoids piping
     through gzip, which can silently hide a failed dump.
   - PATH explicitly includes /usr/local/bin and /root/.local/bin since
     cron's default PATH is minimal (often just /usr/bin:/bin) and won't find
     aws/docker installed in those locations.

5. Test the script manually first:
     sudo /usr/local/bin/postgres_backup.sh
   Confirm a new object appears in the R2 bucket/subfolder afterwards.

6. Prepare cron to run the backup script at regular intervals:
   a) install cron if not already installed:
    ```
      sudo apt-get install cron
    ```
   b) enable cron to start at boot:
    ```
        sudo systemctl enable cron
        sudo systemctl status cron
    ```
   c) edit root's crontab (must be root - the script needs docker exec access):
    ```
        sudo crontab -e
    ```
   d) add this line to run the backup at 2 AM, 10 AM, and 6 PM every day,
      logging to a file with timestamps:
    ```
        0 2,10,18 * * * /usr/local/bin/postgres_backup.sh >> /opt/postgres-backups/postgres_backup.log 2>&1
    ```
      IMPORTANT: do NOT prefix the line with a username (e.g. "root"). That
      6-field "user" syntax is only valid in /etc/crontab or /etc/cron.d/*
      files. In a per-user crontab (crontab -e), the line has only 5 time
      fields followed directly by the command. Adding "root" here makes cron
      try to execute a command literally named "root", which fails with:
        /bin/sh: 1: root: not found
      (repeated on every scheduled run, with no timestamp - this was the
      actual cause of "works manually, fails via cron").

   e) verify the log file is being written after the next scheduled run:
     ```
        tail -f /opt/postgres-backups/postgres_backup.log
     ```
