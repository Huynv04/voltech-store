#!/bin/sh
set -eu
umask 077
cd "$(dirname "$0")/../.."
backup_dir=${BACKUP_DIR:-backups}
mkdir -p "$backup_dir"
backup="$backup_dir/voltech-$(date -u +%Y%m%dT%H%M%SZ).dump"
temp=$(mktemp "$backup.XXXXXX")
trap 'rm -f "$temp"' EXIT
trap 'exit 1' HUP INT TERM

docker compose exec -T postgres-db pg_dump -U postgres -d voltech_store_db --format=custom --no-owner --no-privileges > "$temp"
docker compose exec -T postgres-db pg_restore --list < "$temp" >/dev/null
mv "$temp" "$backup"
find "$backup_dir" -maxdepth 1 -type f -name 'voltech-*.dump' -mtime +14 -delete
printf '%s\n' "$backup"
