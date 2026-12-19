# syntax=docker/dockerfile:1

# ---- Build -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY src/InventoryManager/InventoryManager.csproj src/InventoryManager/
RUN dotnet restore src/InventoryManager/InventoryManager.csproj

COPY src/ src/
RUN dotnet publish src/InventoryManager/InventoryManager.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---- Runtime -----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# All persistent state (SQLite db + data-protection keys) lives in /data.
# Mount a host folder there: -v /srv/inventory/data:/data
RUN mkdir -p /data && chown $APP_UID:$APP_UID /data
VOLUME /data

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataDirectory=/data

COPY --from=build /app/publish .

# Account management is server-side only:
#   docker exec -it inventory-manager inventory-user add <username>
RUN printf '#!/bin/sh\nexec dotnet /app/InventoryManager.dll user "$@"\n' > /usr/local/bin/inventory-user \
 && chmod 755 /usr/local/bin/inventory-user

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "InventoryManager.dll"]
