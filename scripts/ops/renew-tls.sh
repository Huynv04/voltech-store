#!/bin/sh
set -eu
cd "$(dirname "$0")/../.."
docker compose -f docker-compose.yml -f deploy/compose.tls.yml run --rm --no-deps certbot renew
docker compose -f docker-compose.yml -f deploy/compose.tls.yml exec -T frontend-web nginx -s reload
