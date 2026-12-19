#!/bin/sh
# Pull the latest code from GitHub, rebuild the image and restart the app. Data in DATA_DIR is kept.
set -e
cd "$(dirname "$0")"
docker compose build --pull --no-cache
docker compose up -d
docker image prune -f >/dev/null
docker compose ps
