#!/usr/bin/env bash
# Create a new sign-in for Inventory Manager. Asks for the username and password.
set -euo pipefail
cd "$(dirname "$0")"
CONTAINER_NAME=$(grep -E '^CONTAINER_NAME=' .env 2>/dev/null | cut -d= -f2- || true)
CONTAINER_NAME=${CONTAINER_NAME:-inventory-manager}

read -rp "New username: " username
[ -n "$username" ] || { echo "Username can't be empty." >&2; exit 1; }
read -rp "Display name (optional, Enter to skip): " display

read -rsp "Password (8+ characters): " pw1; echo
read -rsp "Password again: " pw2; echo
[ "$pw1" = "$pw2" ] || { echo "Passwords don't match." >&2; exit 1; }

args=(add "$username" --password-stdin)
[ -n "$display" ] && args+=(--name "$display")
printf '%s\n' "$pw1" | docker exec -i "$CONTAINER_NAME" inventory-user "${args[@]}"
