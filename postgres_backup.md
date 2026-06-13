Postgres backup runs on host linux Ubuntu server
Require SDK, tools and permissions to access the database and file system
1. Install PostgreSQL client tools if not already installed:
   sudo apt-get update
   sudo apt-get install postgresql-client
2.Create a backup directory if it doesn't exist:
 sudo mkdir -p /path/to/backup/directory
3. Create a sh file to take a backup and upload to the cloud storage (/usr/local/bin/postgres_backup.sh):
   a) The sh file should contain the following commands:
		#!/bin/bash
		# Set environment variables
		export PGHOST=$1
		export PGUSER=$2
		export PGDATABASE=$3
		export PGPASSWORD=$4
		export R2_ENDPOINT=$5
		export R2_BUCKET=$6
		export R2_SUBFOLDER=$7
		# Take backup and upload to cloud storage				

	a) Requirements:
		We need to pass the specific env. variables to the sh file to take backup and upload to the cloud storage
		The env. variables can be read from postgres containers:						
			PGHOST=$(docker exec $CONTAINER printenv HOSTNAME)
			PGUSER=$(docker exec $CONTAINER printenv POSTGRES_USER)
			PGDATABASE=$(docker exec $CONTAINER printenv POSTGRES_DB)
			PGPASSWORD=$(docker exec $CONTAINER printenv POSTGRES_PASSWORD)

			R2_ENDPOINT=$(docker exec $CONTAINER printenv R2_BACKUP_BUCKET)
			R2_BUCKET=$(docker exec $CONTAINER printenv R2_BACKUP_BUCKET)
			R2_SUBFOLDER=$(docker exec $CONTAINER printenv R2_BACKUP_SUBFOLDER)

5. Prepare crond to run the backup script at regular intervals:
   a) install crond service if not already installed:
		sudo apt-get install cron
   b) configure crond service to run start at boot time:
		sudo systemctl enable cron
		sudo systemctl status cron
   c) create cron job to run the backup script at regular intervals:
		 crontab -e (to edit the crontab file with nano)
		 if you wish you can connect via Visual Studio Code to edit the crontab file with SSh Extension

		
	
