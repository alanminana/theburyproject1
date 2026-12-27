# TheBuryProject

ERP web para comercios: ventas (contado, tarjeta y crédito personal), cotizador, caja, clientes, productos e inventario, proveedores y órdenes de compra, créditos y mora, seguridad por roles y permisos.

Aplicación ASP.NET Core (.NET 10, MVC + Razor) con Entity Framework Core sobre SQL Server. En producción corre en contenedores Docker detrás de Caddy (HTTPS), accesible solo desde la red del local y por Tailscale.

```text
Equipos del local y de Tailscale ── https://<IP del servidor> ──> Caddy (443) ──> app:8080 ──> db:1433 (SQL Server Express)
```

## Instalar en un servidor

La plataforma de referencia es **Ubuntu con Docker Engine**. El camino completo, paso a paso y con qué revisar en cada uno, es el
instructivo [docs/instalacion-definitiva.md](docs/instalacion-definitiva.md). En resumen, primero el anfitrión (Docker y firewall) y
después el ERP:

```bash
sudo apt-get update && sudo apt-get install -y git
git clone https://github.com/alanminana/theburyproject1.git ~/theburyproject && cd ~/theburyproject
sudo scripts/install/server-linux-bootstrap.sh --user "$USER" --allow-from 192.168.1.0/24 --admin-from 192.168.1.20 \
     --backup-dir /srv/bury-backups --tailscale --harden-ssh --no-sleep --timezone America/Argentina/Buenos_Aires --dry-run
# revisar la salida, repetir sin --dry-run, cerrar la sesión y volver a entrar
cd ~/theburyproject && scripts/install/install.sh --admin-email correo@dominio.com --domain 192.168.1.10 \
     --backup-dir /srv/bury-backups --fiscal-v2-desde "$(date -u +%Y-%m-%dT%H:%M:%SZ)" --schedule
```

`192.168.1.0/24` es la red del local: quién puede abrir el ERP. `192.168.1.20` es la PC del administrador: quién puede administrar por
SSH. `192.168.1.10` es la IP del servidor, reservada en el router: la dirección del ERP es `https://192.168.1.10`. `--fiscal-v2-desde`
fija desde cuándo rige el redondeo fiscal V2: la fecha de la instalación, que no se cambia después.

> **`ufw` no protege los puertos que publica Docker.** El 443 lo filtra `bury-firewall`, que instala el bootstrap. Verificarlo desde un equipo no autorizado.

- **Desde afuera del local:** la misma dirección por Tailscale, con una ruta /32 al servidor. Instructivo, paso 17.
- **Actualizar:** en el servidor, `scripts/install/actualizar.sh`. Si ya está al día, lo dice y revisa la instalación. Si hay una versión
  nueva, muestra qué trae y pregunta antes de instalarla, con el CI en verde y un respaldo probado. Instructivo, «Actualizar el ERP».

Detalle de cada script: [docs/instalacion-servidor.md](docs/instalacion-servidor.md) §4. Perder el servidor sin haber resguardado afuera
los respaldos **y** los secretos es perder los datos: [docs/operacion-servidor-ubuntu.md](docs/operacion-servidor-ubuntu.md) §3 y §6.

**Alternativa Windows 10/11 con Docker Desktop (WSL2):** clonar dentro de WSL y, en PowerShell como administrador:

```powershell
cd \\wsl.localhost\<distro>\home\<usuario>\theburyproject1\scripts\install
powershell -ExecutionPolicy Bypass -File .\install-windows.ps1 -AdminEmail correo@dominio.com -DryRun   # primero en seco
powershell -ExecutionPolicy Bypass -File .\install-windows.ps1 -AdminEmail correo@dominio.com
```

Preparación y límites: [guía de instalación](docs/instalacion-servidor.md) §3.

## Desarrollo local

Windows es el entorno principal de desarrollo. Requisitos: SDK de .NET 10 (ver `global.json`), SQL Server LocalDB con `sqlcmd`, Git y Node.js (solo para los tests E2E).

El ERP local se arranca con el lanzador, que se niega si el código no es el de `origin/main` o si la base no coincide con sus migraciones:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\iniciar-erp-local.ps1
```

Configuración inicial, base nueva y migraciones: [docs/desarrollo-local.md](docs/desarrollo-local.md).

Tests:

```bash
dotnet test TheBuryProyect.Tests          # unitarios e integración (xUnit, SQLite en memoria)
npx playwright test                       # E2E de navegador (ver docs/ci-playwright-e2e.md)
```

## Estructura

| Carpeta | Contenido |
|---|---|
| `Controllers/`, `Areas/` | Controladores MVC |
| `Services/`, `Data/`, `Models/`, `ViewModels/` | Lógica de negocio sobre `AppDbContext`, entidades y modelos de vista |
| `Views/`, `wwwroot/` | Vistas Razor, CSS (paleta centralizada en `palette.css`) y JS |
| `Migrations/` | Migraciones de EF Core |
| `TheBuryProyect.Tests/`, `e2e/` | Tests de .NET y Playwright |
| `scripts/` | Instalación, deploy/rollback y backups |
| `docker/`, `docker-compose*.yml`, `Caddyfile` | Contenedores y proxy |
| `docs/` | Documentación (estándar de UI, backups, despliegue, cierres de módulos) |

## Documentación útil

- [Desarrollo local](docs/desarrollo-local.md)
- [Instalación definitiva (Ruta N)](docs/instalacion-definitiva.md) · [Instalación del servidor](docs/instalacion-servidor.md) · [Operación y recuperación](docs/operacion-servidor-ubuntu.md)
- [Red, firewall y acceso LAN/VPN](docs/red-privada-lan-vpn.md) · [Tailscale](docs/p05-tailscale-acceso-remoto.md)
- [Sincronización GitHub / Windows / Ubuntu](docs/sincronizacion-entornos.md) · [Evidencias y límites](docs/evidencias-instalacion.md)
- [Despliegue a producción](docs/despliegue-produccion.md) · [Deploy y rollback](docs/deploy-rollback.md)
- [Backups y restauración](docs/backup-restore.md)
- [Estándar de UI](docs/ui/ERP-UI-STANDARD.md)
- [CI y E2E](docs/ci.md)

## Seguridad

No subir `.env`, claves ni backups al repositorio. El `.env` contiene todos los secretos y no está incluido en los backups: guardarlo en un gestor de contraseñas.
