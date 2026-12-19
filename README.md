# Inventory Manager

Inventory, sales and filament-cost tracking for a small 3D-printing business.
.NET 10 Blazor (interactive server) · SQLite · installable PWA · runs in Docker.
Production URL: https://inventory.sournerd.com

## Run with Docker

```sh
docker compose up -d --build
```

- The `data` folder is created if missing; on startup the container makes it writable for its non-root `app` user (UID 1654), then runs the app as that user.
- The app listens on port **8080**. Put a reverse proxy (Caddy, nginx, Traefik…) in front for HTTPS.
- Everything persistent lives in the container's **`/data`** folder (mapped to `./data` on the host):
  `inventory.db` (SQLite), `photos/`, and `keys/` (sign-in cookie keys).
- Back up by copying the `data` folder (stop the container first, or use `sqlite3 inventory.db ".backup ..."`).
- Dates display in the `TimeZone` set in `docker-compose.yml` (IANA id, default `America/New_York`).

## Users

There is **no sign-up or user management in the web app**. Accounts are managed only from the server:

```sh
docker exec -it inventory-manager inventory-user add alice --name "Alice"   # prompts for a password
docker exec -it inventory-manager inventory-user passwd alice               # new password, signs out her sessions
docker exec -it inventory-manager inventory-user disable alice              # blocks sign-in, keeps history
docker exec -it inventory-manager inventory-user enable alice
docker exec -it inventory-manager inventory-user list
```

If the container isn't running, use `docker compose run --rm inventory inventory-user …` instead.
For scripts, add `--password-stdin` and pipe the password in.

Create the first account right after the first deploy; the app is unusable until one exists.

Passwords are stored as salted hashes (PBKDF2-HMAC-SHA512, random 128-bit salt per password,
600,000 iterations, via ASP.NET Core Identity's password hasher). Every change to products, categories,
filament types, transactions and expenses records which user made it.

## Develop locally

```sh
dotnet run --project src/InventoryManager --launch-profile http   # http://localhost:5112
```

In Development the database lives in `src/InventoryManager/App_Data/` and is filled with sample data,
including a demo sign-in defined in `src/InventoryManager/Data/DevSeed.cs` (never created in Production).

Schema changes: `dotnet ef migrations add <Name> -o Data/Migrations` from `src/InventoryManager`
(migrations are applied automatically at startup). Regenerate the PWA icons with `python tools/generate-icons.py`.
