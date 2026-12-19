#!/bin/sh
# Starts as root just long enough to make /data writable for the app user
# (Docker creates a missing host folder as root), then runs the app as that user.
set -e
APP_UID="${APP_UID:-1654}"

if [ "$(id -u)" = "0" ]; then
    mkdir -p /data
    # Only touch what isn't already owned by the app user, so restarts stay fast.
    if ! find /data \! -user "$APP_UID" -exec chown "$APP_UID:$APP_UID" {} + 2>/dev/null; then
        echo "Warning: couldn't change ownership of /data. If the app can't write there, run on the host:" >&2
        echo "  sudo chown -R $APP_UID:$APP_UID <your data folder>" >&2
    fi
    exec setpriv --reuid="$APP_UID" --regid="$APP_UID" --init-groups "$@"
fi

exec "$@"
