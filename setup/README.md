# Inventory Manager: server setup

This folder is all you need on the server. The compose file downloads the code from GitHub and builds it,
so there's nothing to check out.

## First time

```bash
# 1. Copy this folder to the server and go into it
cd setup

# 2. Create the data folder (the app runs as user 1654)
sudo mkdir -p ./data && sudo chown 1654:1654 ./data

# 3. Build from GitHub and start it on port 1390
docker compose up -d --build

# 4. Create your account (there is no sign-up page). Asks for a username and password.
./add-user.sh
```

Then open `http://<server>:1390`, or point your reverse proxy for `inventory.sournerd.com` at port 1390.

## Update to the latest code

```bash
./update.sh
```

This pulls the latest `main` from GitHub, rebuilds and restarts. Your data stays put.

## Settings (`.env`)

| Setting | What it does |
|---|---|
| `HOST_PORT` | Port on the server (default 1390) |
| `DATA_DIR` | Folder on the server for the database, photos and keys. Back it up. |
| `GIT_REF` | Branch or tag to build (default `main`) |
| `TIME_ZONE` | Time zone used to show dates |

## Accounts

```bash
./add-user.sh          # asks for username, optional display name, and password
./change-password.sh   # asks for username and new password; signs them out elsewhere
```

Other account commands:

```bash
docker exec -it inventory-manager inventory-user list
docker exec -it inventory-manager inventory-user add <username>
docker exec -it inventory-manager inventory-user passwd <username>
docker exec -it inventory-manager inventory-user disable <username>
docker exec -it inventory-manager inventory-user enable <username>
```
