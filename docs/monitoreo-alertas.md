# Monitoreo y alertas del ERP

## Decisión y alcance

Un agente Python 3.10+ del **host Linux Docker Engine**, sin paquetes Python externos,
y un **observador externo** que avisa cuando deja de llegar el heartbeat del agente: Healthchecks.io
(OP-09, 2026-12-16, ver «Observador externo» abajo). Uptime Kuma quedó descartado.
El agente no modifica cargas, permisos SQL, migraciones ni datos; no hace limpieza automática.
Solo añade señales atómicas a los scripts existentes después de verificar sus resultados.

| Alternativa | Ventaja | Limitación / decisión |
|---|---|---|
| Solo Kuma | HTTP/TLS, histórico y notificaciones fáciles | No resuelve capacidad SQL, backups verificados, recursos ni OOM persistente |
| Agente del host + observador externo | Dos piezas pequeñas; sin socket Docker en el dashboard; histórico local y externo | Elegida; el observador externo es Healthchecks.io desde OP-09 (2026-12-16), no Kuma; requiere mantener el agente y configurar el receptor |
| Prometheus + exporters + Grafana + Alertmanager (+ Loki) | Métricas centralizadas y consultas avanzadas | Excesivo ahora; considerar al operar varios hosts o necesitar series más ricas |

Kuma en el mismo servidor **no puede avisar que murió todo el servidor**. El observador externo
y un canal independiente son parte de la puesta en producción, no una mejora opcional.
Hasta configurarlos, la cobertura de pérdida del host/energía/red queda pendiente.

## Auditoría anterior a los cambios

Camino canónico: `docker-compose.yml`, `Dockerfile`, `Caddyfile`, `Program.cs`,
`scripts/backup/` y `docs/backup-restore.md`. Estaban modificados o sin seguimiento
antes de este trabajo; se preservan. La versión efectiva es .NET 10, pese al texto
que entonces figuraba en AGENTS.md (corregido el 2026-11-27). No se tocó código ERP.

Señales existentes: live independiente de SQL; ready abre conexión SQL y devuelve 503
ante fallo; healthcheck SQL cada 10 s; readiness Docker cada 30 s (3 fallos, inicio 90 s);
restart `unless-stopped` para permanentes; `no` para migraciones/inicialización;
salida de migraciones bloquea el arranque si no es cero; límites CPU/RAM;
logs Docker 10 MB × 3; named volumes para SQL, keys, uploads, App_Data y Caddy.
`unhealthy` informa un estado: la restart policy no lo reinicia por sí mismo.

Backups: full diario, log cada 15 min, archivos diarios, retención local y offsite;
`CHECKSUM`, `VERIFYONLY`, SHA256, comprobación de tar y rclone check (download cuando
no hay hash común). Restore de prueba semanal ya implementado. Los logs estaban
rotados, pero no había estado estructurado persistente para alertas.

Faltaban: notificación, deduplicación/resolved, histórico de recursos, observador externo,
captura persistente de OOM, vigilancia de filesystem/volúmenes/SQL/TLS y caducidad de backups.
La rotación Docker no cubre errorlog/dumps SQL; `/var/log/bury-backup-errors.log` se rota con `/etc/logrotate.d/bury-backup` (lo instala `install-schedule.sh --install`).
Su crecimiento queda incluido en filesystem/volumen; revisar su retención operativa.

## Señales, frecuencia y severidad

`INFO`: normalidad, recuperación o reconocimiento. `WARNING`: margen reducido o reinicio
aislado. `CRITICAL`: indisponibilidad, integridad/cobertura desconocida, OOM o capacidad urgente.
Una muestra ausente nunca resuelve una alerta. Fallar un colector genera `collector.*` crítico.
Live/ready requieren HTTP 200, sin redirección y cuerpo `Healthy`; una página de login
con 200 no oculta una ruta de health mal configurada. Al cruzar 85% de disco se genera
una señal de acción independiente, sin esperar el cooldown de la advertencia del 70%.

| Componente | Señal | Warning | Critical |
|---|---|---|---|
| ERP / Caddy público | `/`, live, ready cada 60 s, validación TLS normal | — | HTTP distinto de 200/error durante 120 s |
| Dependencia SQL | live funciona, ready falla | — | Ready down 120 s; revisar SQL, no asumir causa única |
| app/db/caddy | missing/stopped/paused/dead/restarting/unhealthy/starting | — | Estado anormal durante 120 s |
| Reinicios | aumento de RestartCount por ID | Un incremento; recuerda 10 min | ≥3 incrementos en 10 min |
| OOM | eventos Docker continuos + OOMKilled de inspect | — | Inmediato, persistente hasta reconocimiento |
| migrate/db-init | one-shot termina | — | Exit distinto de cero; exit 0 no alerta |
| Filesystem | porcentaje y GiB libres cada 60 s | ≥70%, acción ≥85%, o <20 GiB | ≥90% o <10 GiB |
| Volúmenes / backups | `du -sx`, cada 15 min | ≥20 GiB por defecto | ≥40 GiB por defecto |
| Crecimiento | comparación con base de hasta 24 h; mínimo 1 h | ≥2 GiB/día | ≥4 GiB/día |
| SQL Express 2022 | suma archivos ROWS asignados / 10 GiB | ≥70% (7 GiB) | ≥85% (8,5 GiB) |
| SQL log | archivos LOG asignados, separado de datos | ≥2 GiB | ≥5 GiB |
| Certificado | cadena/hostname válidos y días restantes, 15 min. Hoja de vida corta (≤7 días, p. ej. los ~12 h de la CA interna de Caddy): fracción de vida restante | ≤21 días; hoja corta: <25 % de su vida (Caddy renueva con ~33 %: señal de renovación fallando) | ≤7 días; hoja corta: <10 %; inválido/error de TLS también crítico |
| Backups | resultado verificado, no mera presencia | Ver ventanas siguientes | Falta, inválido, fallo o supera máximo |
| Canal / agente | webhook, errores de recolección y heartbeat | Canal no configurado | Push externo vencido o colector fallando |

Medición de disco: `/`, DockerRootDir obtenido de `docker info`, BACKUP_DIR y todos los
mountpoints de volúmenes del proyecto (incluye SQL, keys, uploads, App_Data y certificados).
Los porcentajes describen el filesystem que alberga cada volumen, no una cuota inexistente.
Configurar `disk_paths` para cualquier montaje adicional. Ausencia o permisos insuficientes
producen alerta; nunca se presentan como 0% usado. En Docker Desktop los mountpoints del
daemon están en otra VM: ejecutar el agente en el host Linux definitivo, no Windows/WSL cliente.

20/10 GiB son pisos iniciales, **ajustarlos** para reservar además espacio para dos fulls,
el mayor restore temporal, imágenes y crecimiento diario. 20/40 GiB por volumen son presupuestos
iniciales configurables globalmente: revisarlos según tamaños reales. No hay borrado automático.
El crecimiento es estimación desde la base diaria; saltos de backups/preasignación SQL requieren interpretación.

| Servicio | Límite de referencia | CPU (del límite) | RAM (del límite) |
|---|---|---|---|
| app | 2 CPU / 2 GiB | ≥80% warning, ≥95% critical, 5 min | ≥80% / ≥95%, 3 min |
| db | 4 CPU / 3 GiB | ≥80% / ≥95%, 5 min | ≥85% / ≥95%, 3 min |
| migrate mientras corre | 4 CPU / 3 GiB | ≥80% / ≥95%, 5 min | ≥80% / ≥95%, 3 min |
| caddy | 1 CPU / 256 MiB | ≥80% / ≥95%, 5 min | ≥80% / ≥95%, 3 min |
| host | CPU total / MemAvailable | ≥80% / ≥95%, 5 min | ≥80% / ≥95%, 3 min |

Se leen los límites efectivos de Docker, no se asumen los defaults. 180% de `docker stats`
en app limitada a 2 CPU es 90% de su presupuesto. Docker stats descuenta caché inactiva en
Linux: no es garantía contra OOM por picos entre muestras. Los umbrales requieren muestras
continuas; un hueco >180 s reinicia la ventana. Revaluar con carga representativa.

SQL: consulta pequeña de `sys.database_files` cada 15 min, timeouts 5/10 s; conexión de
disponibilidad cada minuto indirectamente por readiness y healthcheck SQL. Datos son tamaño
**asignado**, conservador para capacidad; el log no cuenta en los 10 GiB de Express 2022.
No se usan scans de tablas, DBCC periódicos ni nuevos grants. La consulta ejecuta sqlcmd dentro
del contenedor db con su identidad administrativa existente; la password no sale del contenedor
ni aparece en argumentos del host. Esto requiere confiar en el agente como administrador Docker.

## Backups y restore

| Evidencia | Warning | Critical / máximo |
|---|---|---|
| Full verificado | 26 h | 30 h |
| Log verificado | 30 min | 45 min |
| Archivos verificados | 26 h | 30 h |
| Offsite SQL verificado | 30 min | 45 min |
| Offsite archivos verificado | 26 h | 30 h |

`BACKUP_DIR/monitor-status/*.json`: escritura atómica, modo restringido; se marca éxito
solo después de los checks existentes (VERIFYONLY+SHA256 para SQL; validación tar+SHA256 para
archivos; rclone copy+check para offsite). `run-<modo>` registra el exit final, incluidos errores
de prerrequisitos. Exit 4 ocupado no reemplaza la evidencia anterior; la edad sigue avanzando.
Un backup log omitido por recovery SIMPLE **no** renueva la fecha de éxito del log.
Un full bueno no silencia un fallo offsite. Un éxito `all` posterior tampoco borra un fallo de
una ejecución manual `full`: repetir ese modo y comprobarlo. Un archivo existente sin evidencia
verificada no se considera válido. Los backups anteriores al cambio requieren una ejecución nueva.
No se rehashean bases grandes cada minuto; una modificación posterior del archivo se detecta
durante las verificaciones de restauración existentes, no por esta lectura de estado.

Conservar VERIFYONLY en **cada backup**, restore real **semanal** con `restore-test.sh`
(base temporal y DBCC CHECKDB, ya programado) — su resultado lo publica `monitor-status/restore-test.json` y el monitor alerta por fallo (CRITICAL) o por vencido (8 d warning / 10 d critical, `restore_test` en `config.json`; sin archivo mide desde la primera observación). El monitor local no detecta la caída total del sitio (ver `offsite-monitoring-activacion.md` §5), disaster drill completo **trimestral**
en servidor aislado desde offsite incluyendo claves y archivos. Una base pequeña justifica
el restore semanal; VERIFYONLY no demuestra recuperación funcional. Registrar RPO/RTO y
resultado del drill. Este bloque no ejecuta DR ni cambia el scheduler/retención de backups.

## Instalación en el host definitivo

Requisitos: Linux Docker Engine, Docker CLI, Python ≥3.10, bash, GNU du, systemd,
acceso del servicio al daemon y lectura de los discos. Sin librerías pip.
Las rutas de ejemplo asumen checkout en `/opt/theburyproject`.

```bash
sudo install -d -m 0700 /etc/bury-monitor /var/lib/bury-monitor
sudo install -m 0600 scripts/monitoring/config.example.json /etc/bury-monitor/config.json
sudo install -m 0600 scripts/monitoring/monitor.env.example /etc/bury-monitor/monitor.env
# Editar config.json: project EXACTO de Compose, database, base_url real, backup_dir y umbrales.
# Editar monitor.env: URL webhook, bearer opcional y URL Push externa, sin llevarlos a Git.
sudo install -m 0644 scripts/monitoring/bury-monitor.service /etc/systemd/system/
sudo systemd-analyze verify /etc/systemd/system/bury-monitor.service
sudo systemctl daemon-reload
sudo systemctl enable --now bury-monitor
sudo journalctl -u bury-monitor -n 30 --no-pager
```

Servicio root por lectura de volúmenes y Docker (equivalente a administrador); no agrega puertos.
Filesystem del servicio protegido, solo escribe `/var/lib/bury-monitor`, memoria 192 MiB,
CPU 25% de un core, I/O idle. No se instala automáticamente en esta estación Windows.
`ProtectHome=true` implica que el checkout/backups no deben estar bajo `/home`.
El lock de proceso evita dos agentes simultáneos. Excepciones de collectors se aíslan;
una falla fatal del proceso la reinicia systemd y debe detectarla el heartbeat externo.

## Observador externo: elección (OP-09, 2026-12-16)

El observador externo tiene un solo trabajo que el resto no cubre: avisar **fuera del sitio** cuando el servidor, la
red o la energía caen del todo y el agente deja de enviar su heartbeat. Las alertas del propio agente ya salen por
Telegram con el relevo, y la PC administradora solo avisa en su pantalla.

| Candidato | Trivy 0.70.0, altas / críticas (críticas con arreglo publicado) | Qué pide | Resultado |
|---|---|---|---|
| Uptime Kuma 2 (con Chromium) | 1.281 / 21 (12) | Otro equipo, mantener la imagen | Descartado |
| Uptime Kuma 2-slim (y -rootless) | 259 / 13 (8) | Otro equipo, mantener la imagen | Descartado: no cumple «sin críticas con arreglo publicado» |
| Gatus v5.38.0 | 13 / 0, todas de dependencias Go | Otro equipo en **otro sitio**; push por POST con token, que `monitor.py` no envía | Alternativa propia si no se quiere un servicio de terceros |
| Healthchecks autoalojado | 65 / 0 | Otro equipo, base de datos y SMTP; Telegram exige HTTPS | Más pesado que Gatus |
| **Healthchecks.io** (servicio, plan gratuito) | Nada que instalar ni mantener | Registro del propietario (correo); 20 chequeos | **Elegido** |

Por qué Healthchecks.io: ya está fuera del sitio, que es justamente lo que hace falta; no se instala ni se parchea nada;
el ERP no le manda datos, solo un ping a una URL con un código; tiene Telegram nativo, y `monitor.py` y
`activar-canales.sh` ya lo soportan como estilo por defecto (`BURY_MONITOR_HEARTBEAT_STYLE=healthchecks`).
Si el propietario prefiere no depender de un tercero, la alternativa es Gatus v5.38.0 fijado por digest en un equipo de
otro sitio, que además necesita un estilo `gatus` nuevo en `monitor.py` (POST con token Bearer).

Validado el 2026-12-16 con el código real de `monitor.py` contra Healthchecks autoalojado (misma API de ping, datos
sintéticos): `--test-channel` entrega el heartbeat (estado arriba), un ciclo con problemas manda `/fail` (caído), el
siguiente ciclo sano lo levanta y, tras el plazo y la gracia sin pings, el chequeo queda caído y lo registra
`sendalerts`. Ninguna salida imprime la URL. Evidencias: `QA-AUDITORIA\cierre-residual-operativo-20261216\op09`.

Puesta en marcha, en la operación real:

1. El propietario crea la cuenta en Healthchecks.io con un correo de la empresa y un chequeo «Agente del servidor»:
   período 2 min y gracia 3 min, los valores probados (el agente manda un ping por ciclo, cada `interval_seconds` = 60 s).
2. En la integración de Telegram, agregar el mismo chat que recibe las alertas del agente y probarla desde su página.
3. En el servidor, `sudo bash scripts/monitoring/activar-canales.sh --heartbeat` con la URL de ping y el estilo
   `healthchecks`. Prueba el canal completo y reinicia el monitor.
4. Prueba real: detener `bury-monitor` (o desenchufar el equipo en una ventana acordada) y comprobar que el aviso llega
   por Telegram después del plazo y la gracia; volver a levantarlo y comprobar el aviso de recuperación.

## Uptime Kuma: observador externo (descartado en OP-09)

Se conserva por referencia. `docker-compose.monitoring.yml` sigue fijando la 2.5.5, que no debe instalarse.

```bash
docker compose -f docker-compose.monitoring.yml up -d
# Desde el equipo del operador: túnel al observador, no al ERP si son distintos hosts.
ssh -L 3001:127.0.0.1:3001 operador@observador
```

Abrir `http://127.0.0.1:3001`, crear administrador y mantener autenticación habilitada.
No habilitar página de estado pública. No montar docker.sock. El único puerto agregado
es **127.0.0.1:3001**, TCP. No es alcanzable públicamente.

Crear estos monitores, usando el dominio real cuando exista:

| Nombre | Tipo / destino | Ajustes |
|---|---|---|
| ERP público | HTTPS `https://dominio/` | 60 s, timeout 10 s, 2 retries, HTTP 200 |
| LIVE público | HTTPS `https://dominio/health/live` | Igual, no ignorar errores TLS |
| READY público | HTTPS `https://dominio/health/ready` | Igual; comparar con LIVE |
| TLS | Reutilizar ERP público | Activar notificación de vencimiento; 21, 14 y 7 días |
| Agente del host | Push | 180 s, 1 retry; URL en BURY_MONITOR_HEARTBEAT |

El agente debe poder alcanzar el endpoint Push del observador por **red privada existente**
o endpoint HTTPS autenticado del observador. El compose loopback por sí solo no proporciona
esa ruta: prepararla en la infraestructura del observador sin abrir un puerto administrativo
del ERP. No configurar firewall/SSH ni dominio real como parte de este bloque.
Si no hay conectividad privada preparada, mantener Push pendiente, no fingir cobertura externa.

Configurar un canal soportado por Kuma (email/Telegram/webhook), probar desde su UI, activar
recuperación y recordatorio cada 60 intervalos (~1 h); asociarlo a todos los monitores.
No pegar directamente una URL Slack/Discord al agente: el agente envía JSON genérico, requiere
un receptor que acepte ese contrato. Kuma sí adapta sus proveedores nativos.

## Alertas, persistencia y límites

Agente: POST JSON `{event_id,key,severity,status,time,detail}`, Bearer opcional, timeout 8 s;
HTTP 2xx confirma. El receptor debe deduplicar `event_id` (entrega al menos una vez).
Cambio de estado y resolved producen eventos; un incidente igual se recuerda cada **3600 s**.
Cola persistida antes del envío; reintento ≥60 s, máximo 10 envíos por ciclo; también reintenta
señales lentas aunque ese ciclo no vuelva a medirlas. Conserva firing y resolved si se corta el canal.
Cola acotada a 100 transiciones por señal: bajo una interrupción muy prolongada se conservan
primera y últimas; el histórico local retiene todas las transiciones dentro de su ventana.
La ausencia de canal no bloquea la recolección; figura como warning. Fallos de entrega/recolección
marcan Push down; URL/token no se imprimen. Si Push tampoco llega, su vencimiento avisa desde fuera.
Cada regla tiene su clave: pueden llegar alertas correlacionadas HTTP/db/app; no hay agrupación causal.

OOM: streaming continuo de eventos y registro SQLite antes de la siguiente muestra. Sobrevive a
restart/recreate del contenedor y reinicio del agente. Reconocimiento manual tras investigación:

```bash
sudo python3 /opt/theburyproject/scripts/monitoring/monitor.py \
  --config /etc/bury-monitor/config.json --ack-oom app
```

El siguiente ciclo emite resolved. Docker solo guarda **256 eventos recientes** para replay;
una caída prolongada del daemon/agente puede perder eventos anteriores, no reconstruibles desde
`OOMKilled=false`. La captura continua reduce esta brecha, pero no la elimina durante un apagón.
El observador externo debe alertar ese período sin cobertura. Exit 137 solo no prueba OOM.

SQLite en `/var/lib/bury-monitor`: estado, incidentes, outbox, OOM y muestras, 30 días.
La purga reutiliza páginas SQLite; no reduce automáticamente el máximo físico ya alcanzado.
Volumen Kuma `monitor-data`: configuración, cuentas, canales e histórico. **Útil**, no dato
crítico del ERP; el histórico es regenerable, la configuración evita rehacer alertas.
Respaldarlo semanalmente y tras cambios: detener SOLO Kuma y copiar su volumen con tar,
o usar snapshot consistente; cifrar porque contiene canales/tokens. Respaldar configuración
del agente en gestor seguro; para SQLite usar su API backup, no copiar solo el .sqlite vivo
ignorando WAL. No se modifica el backup ERP para incluirlos en este bloque.

## Runbook

Ejecutar Compose desde el checkout con el proyecto/entorno correctos. No publicar `compose config`
ni inspect completo: pueden mostrar secretos. Escalar inmediatamente cualquier pérdida de datos,
OOM repetido, disco crítico o ausencia de backups válidos.

| Alerta / significado | Verificar y comando | Cuándo escalar |
|---|---|---|
| READY DOWN + LIVE UP: proceso vivo, dependencia no disponible | `docker compose ps -a db app`; `docker compose logs --tail 100 db app` (revisar localmente) | >5 min o errores SQL de I/O/integridad |
| LIVE/ERP DOWN: ruta/proceso/TLS | `curl --fail --max-time 10 https://DOMINIO/health/live`; `docker compose ps -a app caddy` | >2 min después de descartar mantenimiento |
| Caddy/HTTPS/TLS | `docker compose logs --tail 100 caddy`; `openssl s_client -connect DOMINIO:443 -servername DOMINIO </dev/null 2>/dev/null \| openssl x509 -noout -dates` | Cert inválido ahora o <7 días; revisar DNS/ACME y disco |
| Restart loop/unhealthy | `docker compose ps -a`; `docker compose logs --tail 100 app` | ≥3 reinicios/10 min; no reiniciar indefinidamente |
| OOM | `docker stats --no-stream`; `journalctl -k --since '-1 hour'` | Antes de reconocer si causa desconocida/repetida; revisar cuota y concurrencia |
| CPU/RAM sostenida | `docker stats --no-stream`; `free -h`; `uptime` | Critical sostenido; capturar carga antes de ajustar límites |
| Disco / volumen / crecimiento | `df -h`; `df -i`; `docker system df`; `sudo du -xsh /srv/bury-backups /var/lib/docker/volumes` | 85% plan inmediato, 90% o <10 GiB urgente; nunca prune/borrar uploads automáticamente |
| SQL datos Express | Revisar `sql.data` en histórico; `docker compose exec db df -h /var/opt/mssql` | 7 GiB plan capacidad/licencia; 8,5 GiB urgente, no esperar 10 |
| SQL log / crecimiento | `docker compose ps db`; `tail -n 100 /srv/bury-backups/logs/backup.log` | Revisar log backups/transacciones; no shrink rutinario ni recovery SIMPLE improvisado |
| Full/log/archivos vencido/fallido | `cat /srv/bury-backups/monitor-status/*.json`; `systemctl status cron`; `sudo cat /etc/cron.d/bury-backup` | Log >45 min/full >30 h; reparar causa y ejecutar `bash scripts/backup/backup.sh log` o `full` |
| Offsite | Revisar backup.log localmente, conectividad/cuota y canal secreto del proveedor | No hay copia verificada dentro de ventana; repetir modo correspondiente después de reparar |
| migrate fallido | `docker compose ps -a migrate`; `docker compose logs --tail 100 migrate` | Siempre antes de servir tráfico; no marcar exit 0 ni saltar dependencia |
| collector/canal/Push ausente | `systemctl status bury-monitor`; `journalctl -u bury-monitor -n 50`; revisar `last_sample`/outbox | >3–6 min sin cobertura; comprobar observador y entrega real |

Para inspeccionar histórico sin dependencias adicionales:

```bash
sudo python3 - <<'PY'
import sqlite3
with sqlite3.connect('/var/lib/bury-monitor/monitor.sqlite') as db:
    for row in db.execute("SELECT datetime(ts,'unixepoch'),data FROM history WHERE kind='alert' ORDER BY ts DESC LIMIT 20"):
        print(*row)
PY
```

Los detalles no contienen passwords, pero sí nombres/rutas operativas; mantenerlos privados.
No hay silenciamiento global automático durante backup: la gracia de 120 s absorbe la parada
habitual de 10–15 s y una parada más larga sigue siendo indisponibilidad real.

## Validación reproducible y evidencia

```powershell
python -m unittest discover -s scripts/monitoring -p test_monitor.py -v
$env:BURY_SMOKE_IMAGE = 'theburyproject/erp:<etiqueta de la revisión>'; python scripts/monitoring/isolated_smoke.py
docker compose -f docker-compose.monitoring.yml config --quiet
```

El smoke usa la imagen local de `BURY_SMOKE_IMAGE` (la de la revisión que se valida; sin la variable,
`theburyproject/erp:production-qa`), puertos QA 18891 libre y
subred 172.29.94.0/24 libre. Usa secretos aleatorios propios en `artifacts/monitoring/` ignorado,
un proyecto único y seis volúmenes propios; elimina solo sus contenedores/red, conserva los
volúmenes. Nunca usa volúmenes reales. Acorta el reloj de evaluación de alertas para las pruebas;
los holds y huecos se prueban aparte. Evidencia por ejecución: `report.json` privado en artifacts.

Ver `docs/monitoreo-validacion.md` para resultados, consumo, límites y archivos de este bloque.

## Fuentes verificadas

- [Uptime Kuma: características](https://github.com/louislam/uptime-kuma) y
  [riesgo de acceso Docker desde Kuma](https://github.com/louislam/uptime-kuma/wiki/How-to-Monitor-Docker-Containers).
- [Docker stats y caché](https://docs.docker.com/reference/cli/docker/container/stats/),
  [eventos y replay de 256 entradas](https://docs.docker.com/reference/cli/docker/system/events/).
- [Límites Express 2022](https://learn.microsoft.com/en-us/sql/sql-server/editions-and-components-of-sql-server-2022?view=sql-server-ver17).

## Nota de configuración: copia externa no configurada

`backup_windows` de `config.example.json` incluye `offsite-sql` y `offsite-files`. Cada clave **exige** un estado verificado reciente: en un host sin copia externa (`BACKUP_REMOTE` vacío) generan `backup.offsite-*` CRITICAL permanente. Quitarlas de `/etc/bury-monitor/config.json` mientras no haya offsite, y volver a agregarlas al activarlo (así la ausencia de offsite es una decisión explícita, no un falso incidente). Validado en la VM de ensayo: [p04-p08-preproduccion-ubuntu-vm.md](p04-p08-preproduccion-ubuntu-vm.md).

## Nota de operación: disco y claves retiradas

Una señal de disco se emite **por filesystem** (no por ruta): `/`, `DockerRootDir`, `BACKUP_DIR` y los volúmenes en el mismo dispositivo se agrupan en la primera ruta, con el detalle «same filesystem as N other monitored path(s)». Una clave retirada de `config.json` no resuelve sus alertas abiertas (una muestra ausente nunca resuelve): ciérrelas en el receptor. Evidencia: [p04-p08-matriz-criterios-vm-simulada.md](p04-p08-matriz-criterios-vm-simulada.md).

## Espacio en volúmenes chicos y destino de respaldos en la PC (2026-11-26)

* Los mínimos libres `disk_free_warning_gib` / `disk_free_critical_gib` se acotan al **20 % / 10 % de la capacidad** de cada volumen: un pendrive de 15 GB ya no queda
  en advertencia permanente por no poder tener 20 GiB libres, y sigue alertando al llenarse (además de 70 % / 90 % de uso). En discos grandes no cambia nada.
* Destino de respaldos en la PC (bloque `destino` en `config.json` del observador, ver `backup-restore.md` §6.7): `DESTINO_CAIDO`, `COPIAS_ATRASADAS`,
  `COPIA_DIARIA_ATRASADA`, `ESPACIO_ALTO` / `ESPACIO_CRITICO` y su aviso de recuperación, una vez por cambio. Con la notebook caída no se suman avisos de atraso.
  El atraso se mide con la marca `_ok-sql` / `_ok-files` que `backup.sh` actualiza **solo tras verificar la subida** (no con la fecha de cualquier archivo).
  Límite: lo ve esta PC; con la PC apagada no hay aviso en pantalla (el servidor igual registra el fallo).

## Firewall de los puertos publicados (2026-11-27)

* Señal `firewall.watch`: lee `/var/lib/bury-firewall/estado` (`config.json` → `"firewall": {"enabled": "auto", "stale_seconds": 60}`).
  CRÍTICA con incidente abierto, `detenido`, `config-invalida` o latido de más de 60 s; AVISO con `ilegible`.
* El observador de la PC lee `fw=` al final de la línea de energía y muestra `FIREWALL_ALERTA` (tras dos muestras) y `FIREWALL_OK`. Un
  observador anterior ignora el campo. **Sin webhook ni Telegram configurados, la PC es el único canal**: con la PC apagada no hay aviso en pantalla.
* Respuesta: [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §7. Instalación en la notebook:
  [actualizacion-notebook-firewall.md](actualizacion-notebook-firewall.md).

## Alimentación eléctrica y batería (2026-11-26)

Motivo: el 25/11/2026 el servidor provisional (notebook) quedó 17 h sin corriente, llegó al 2 % y se apagó sin ningún aviso.

**En el servidor** (`monitor.py`, colector `power`; solo `sysfs`, no depende de Docker ni del ERP):

| Señal | Condición | Severidad |
|---|---|---|
| `power.ac` | funciona a batería (sin fuente en línea, o batería `Discharging` aunque la fuente figure conectada) durante `ac_hold_seconds` (60 s) | WARNING; el evento `resolved` es el **restablecimiento** |
| `power.battery` | a batería y carga ≤ `battery_warning` (30 %) | WARNING |
| `power.battery` | a batería y carga ≤ `battery_critical` (15 %) | CRITICAL |

Un evento por cada cambio de estado: estas dos señales **no se repiten** cada `cooldown_seconds`. El estado persiste en SQLite, así que un apagado y reencendido no duplica el corte y emite el restablecimiento al volver. `power.enabled` = `auto` (defecto; sin batería no emite nada), `true` (exige datos) o `false`. La entrega fuera del equipo sigue dependiendo de `BURY_MONITOR_WEBHOOK`: sin canal, las alertas quedan en el historial del agente.

**Observador externo en la PC administradora** (`scripts/monitoring/observador-pc/`): es lo que detecta la caída completa del servidor. Cada 60 s comprueba la red de la PC (si falla, no culpa al servidor), el puerto SSH/HTTPS del equipo, `/health/ready` con la CA propia y la energía. Avisa con una ventana en pantalla y registra en `eventos.log`: equipo caído o recuperado (3 fallos), ERP caído o recuperado, corriente perdida o restablecida, batería 30 % y 15 %, sin lectura de energía y monitor detenido.

La energía se lee con una clave SSH **dedicada** que solo puede ejecutar `bury-estado-energia.sh`:

```
# en el servidor
sudo install -m 755 scripts/monitoring/bury-estado-energia.sh /usr/local/bin/bury-estado-energia
# ~/.ssh/authorized_keys del usuario:
restrict,from="<IP de la PC>",command="/usr/local/bin/bury-estado-energia" ssh-ed25519 AAAA... bury-observador-pc
# huella del servidor, leida EN el servidor (no por la red):  ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub
# en la PC
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\monitoring\observador-pc\instalar-observador.ps1 -Dir D:\bury-observador -Ip <IP> -CaCert <caddy-root-ca.crt> -HostKeyFingerprint SHA256:<huella> -RegistrarTarea
powershell -NoProfile -File D:\bury-observador\observador-pc.ps1 -Dir D:\bury-observador -Once
```

Límites: la PC tiene que estar encendida, con la sesión iniciada y sin suspenderse; no reemplaza un canal externo ni avisa fuera de esa PC. Pruebas: `test_monitor.py` (casos `power_*`) y `observador-pc/test-observador.ps1`.
