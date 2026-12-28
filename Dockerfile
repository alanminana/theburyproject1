# syntax=docker/dockerfile:1

# ---------- Runtime base ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS base
WORKDIR /app

# libfontconfig1 + fonts-liberation: requeridos por QuestPDF (PDFs de cotizaciones, contratos y reportes) en Linux.
# curl: usado por el HEALTHCHECK.
# libc6/libc-bin: CVE-2026-136270 (glibc, escalada local en programas setuid via OUTPUT_CHARSET). El digest de la imagen base trae
# 2.39-0ubuntu8.12; la correccion de Ubuntu 24.04 es 2.39-0ubuntu8.13 (USN-9730-1). El build falla si no se alcanza ese minimo (no se fija
# la version exacta: el repositorio de seguridad retira las anteriores). Retirar cuando el digest base ya la incluya.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libfontconfig1 fonts-liberation curl \
    && apt-get install -y --no-install-recommends --only-upgrade libc6 libc-bin \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc6)" ge 2.39-0ubuntu8.13 \
    && dpkg --compare-versions "$(dpkg-query -W -f='${Version}' libc-bin)" ge 2.39-0ubuntu8.13 \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0 \
    DataProtection__KeysPath=/keys

# Directorios con estado. Se crean con el dueño correcto para que los named volumes
# (que heredan permisos de la imagen en el primer montaje) sean escribibles sin root.
RUN mkdir -p /keys /app/App_Data /app/wwwroot/uploads \
    && chown -R $APP_UID:$APP_UID /keys /app/App_Data /app/wwwroot/uploads

USER $APP_UID
EXPOSE 8080

# ---------- Build ----------
# global.json (SDK 10) participa del build: el SDK de la imagen debe coincidir con el pin (rollForward latestPatch).
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /src

# Solo el .csproj primero: la capa de restore se cachea mientras no cambien las dependencias.
COPY global.json TheBuryProyect.csproj ./
RUN dotnet restore TheBuryProyect.csproj

COPY . .
# Versión visible del ERP (target VersionErp de TheBuryProyect.csproj), como «<commit> <fecha unix>». Con git archive
# (actualizar.sh) ya viene en version-erp.txt; install.sh compila desde el clon, sin .git, y la pasa con --build-arg.
ARG ERP_VERSION=
RUN if [ -n "$ERP_VERSION" ]; then printf '%s\n' "$ERP_VERSION" > version-erp.txt; fi
RUN dotnet publish TheBuryProyect.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Final ----------
FROM base AS final
# A10 (T5): esta imagen entiende el esquema y las reglas de dolares (creditos, cobros, ventas, caja). scripts/deploy/rollback.sh rechaza volver a una
# imagen con soporte MENOR al minimo de scripts/deploy/lib.sh si la base ya tiene operaciones en dolares. Subir el numero cuando una imagen anterior
# dejaria de operar bien los dolares que esta permite crear.
# 2 (tanda de permisos de dolares, 2026-12-19): las operaciones las gobiernan los permisos de cada modulo, sin la autorizacion general de la instalacion.
# Una imagen con soporte 1 veria la instalacion como no autorizada y cerraria la caja en dolares: un cobro pendiente impediria cerrar la caja.
LABEL com.theburyproject.dolares.soporte="2"
WORKDIR /app
COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

# Readiness (incluye SQL Server). La app no ejecuta migraciones (las aplica el servicio `migrate` antes de arrancar), asi que
# los fallos dentro de start-period no cuentan; pasado ese plazo, 3 fallos seguidos (90 s) => unhealthy.
HEALTHCHECK --interval=30s --timeout=5s --start-period=90s --retries=3 \
    CMD curl -fsS http://localhost:8080/health/ready || exit 1

ENTRYPOINT ["dotnet", "TheBuryProyect.dll"]
