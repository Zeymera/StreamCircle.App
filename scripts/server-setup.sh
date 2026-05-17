#!/usr/bin/env bash
# Run ONCE on a fresh Ubuntu 24.04 server before the first deployment.
# Usage: bash server-setup.sh
set -euo pipefail

DOMAIN="streamcircle.app"
DEPLOY_DIR="/opt/streamcircle"
EMAIL="hozler@gmail.com"   # Let's Encrypt notifications

echo "=== Installing Docker ==="
apt-get update -y
apt-get install -y ca-certificates curl gnupg
install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg \
  | gpg --dearmor -o /etc/apt/keyrings/docker.gpg
echo \
  "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] \
  https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo "$VERSION_CODENAME") stable" \
  | tee /etc/apt/sources.list.d/docker.list > /dev/null
apt-get update -y
apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

echo "=== Installing certbot ==="
apt-get install -y certbot

echo "=== Creating deploy directory ==="
mkdir -p "$DEPLOY_DIR/nginx"
touch "$DEPLOY_DIR/.env"
chmod 600 "$DEPLOY_DIR/.env"

echo "=== Setting up nginx snippets and site ==="
mkdir -p /etc/nginx/snippets
ln -sf "$DEPLOY_DIR/nginx/sc-ssl.conf"         /etc/nginx/snippets/sc-ssl.conf
ln -sf "$DEPLOY_DIR/nginx/blazor-proxy.conf"   /etc/nginx/snippets/blazor-proxy.conf
ln -sf "$DEPLOY_DIR/nginx/streamcircle.conf"   /etc/nginx/sites-available/streamcircle
ln -sf /etc/nginx/sites-available/streamcircle /etc/nginx/sites-enabled/streamcircle
rm -f /etc/nginx/sites-enabled/default

echo "=== Obtaining SSL certificate ==="
# Temporarily allow port 80 before nginx starts
certbot certonly --standalone \
  -d "$DOMAIN" -d "www.$DOMAIN" \
  --email "$EMAIL" \
  --agree-tos --non-interactive

echo "=== Setting up auto-renewal ==="
systemctl enable certbot.timer
systemctl start certbot.timer

# Reload nginx after cert renewal
echo '#!/bin/bash
docker exec sc_nginx nginx -s reload' > /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh
chmod +x /etc/letsencrypt/renewal-hooks/deploy/reload-nginx.sh

echo "=== Server ready. Next steps ==="
echo "1. Push to master branch — GitHub Actions will deploy automatically."
echo "2. Access Aspire Dashboard via SSH tunnel:"
echo "   ssh -L 18888:localhost:18888 ubuntu@$DOMAIN"
echo "   Then open http://localhost:18888"
