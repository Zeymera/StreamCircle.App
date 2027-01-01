Check the logs via SSH:ft+tab to cycle)

  # All containers — quick status overview
docker compose -f /opt/streamcircle/docker-compose.yml ps

  # Gateway logs (most likely culprit for 502)
docker logs sc_gateway --tail 200

  # Web app logs
docker logs sc_webapp --tail 200

  # Web API logs (migrations, startup errors)
docker logs sc_webapi --tail 200

  # Follow live (add -f)
docker logs sc_gateway -f

If the gateway container exited, this will tell you why:

docker inspect sc_gateway --format '{{.Stain dev evnete.ExitCode}} {{.State.Error}}'

docker exec -it sc_webapi  /bin/bash # Enter the webapi container to check logs, run migrations, etc.

printenv # Check environment variables inside the container

# location of docker-compose.yml is /opt/streamcircle/docker-compose.yml, so all docker compose commands should be run with -f
/opt/streamcircle/docker-compose.yml 

docker system df # Check disk usage by Docker — if the disk is full, containers may fail to start


#aspire access

ssh -L 18888:localhost:18888 root@<server-ip>

 http://localhost:18888


  1. Check if the DataProtectionKeys table exists:
  docker exec infra-postgres psql -U sc_user -d streamcircle -c "\dt"

  2. Check webapp logs for errors:
  docker logs sc_webapp --tail 100 2>&1 | grep -i "key\|protect\|antiforg\|error\|fail"



  docker exec infra-postgres psql -U sc_user -d streamcircle -c 'SELECT * FROM "OutboxEmail";' # connect to the postgres

docker exec infra-postgres psql -U sc_user -d streamcircle -c 'SELECT tablename FROM pg_tables WHERE schemaname = ''public'';'

  docker compose down -v # Stop and remove containers, networks, volumes (data will be lost)

  # default log path for docker volumes is
server log
/opt/streamcircle/logs
  logs
/Users/hayri/Source/StreamCircle.App/logs/webapi/
/Users/hayri/Source/StreamCircle.App/logs/webapp/
/Users/hayri/Source/StreamCircle.App/logs/gateway/

tail -100 ./logs/webapi/webapi-*.log | grep -i "password\|token\|reset"

# Docker container resource usage (CPU, memory, network) — if a container is consuming too much, it may be unhealthy or causing issues:
docker stats --no-stream

