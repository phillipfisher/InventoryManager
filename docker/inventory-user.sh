#!/bin/sh
# Account management for Inventory Manager:  docker exec -it inventory-manager inventory-user <command>
# Always runs as the app user, so files it creates in /data stay owned by the app.
APP_UID="${APP_UID:-1654}"
if [ "$(id -u)" = "0" ]; then
    exec setpriv --reuid="$APP_UID" --regid="$APP_UID" --init-groups dotnet /app/InventoryManager.dll user "$@"
fi
exec dotnet /app/InventoryManager.dll user "$@"
