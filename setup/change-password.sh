#!/usr/bin/env bash
# Change someone's Inventory Manager password. Signs them out everywhere else.
set -euo pipefail
cd "$(dirname "$0")"
CONTAINER_NAME=$(grep -E '^CONTAINER_NAME=' .env 2>/dev/null | cut -d= -f2- || true)
CONTAINER_NAME=${CONTAINER_NAME:-inventory-manager}

read -rp "Username: " username
[ -n "$username" ] || { echo "Username can't be empty." >&2; exit 1; }

read -rsp "New password (8+ characters): " pw1; echo
read -rsp "New password again: " pw2; echo
[ "$pw1" = "$pw2" ] || { echo "Passwords don't match." >&2; exit 1; }

printf '%s\n' "$pw1" | docker exec -i "$CONTAINER_NAME" inventory-user passwd "$username" --password-stdin
