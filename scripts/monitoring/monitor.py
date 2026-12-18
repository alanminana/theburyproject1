#!/usr/bin/env python3
"""Linux host collector. Standard library only; never reads Compose secrets.

Docker access is administrative. Queries use the existing in-container SQL identity.
No workload changes, cleanup, or automatic remediation are performed.
"""
import argparse
import concurrent.futures
from contextlib import contextmanager
import datetime as dt
import json
import os
from pathlib import Path
import re
import shutil
import signal
import socket
import sqlite3
import ssl
import subprocess
import threading
import time
import urllib.parse
import urllib.request
import uuid

GIB = 1024 ** 3
SERVICES = ("app", "db", "caddy")


def command(args, timeout=20):
    p = subprocess.run(args, capture_output=True, text=True, timeout=timeout)
    if p.returncode:
        # stderr can include credentials from external tools: never forward it.
        raise RuntimeError("command failed: " + args[0])
    return p.stdout.strip()


def http_ok(url, expected_body=None):
    try:
        with urllib.request.urlopen(url, timeout=8) as response:
            if response.status != 200:
                return False
            return expected_body is None or (response.url == url and response.read(128).decode().strip() == expected_body)
    except Exception:
        return False


# Certificados de vida corta con renovacion automatica (la CA interna de Caddy emite hojas de ~12 h): medir "dias restantes" contra
# 21/7 dias daria CRITICAL permanente. Hasta este limite de vida total se mide la FRACCION de vida restante.
SHORT_LIVED_DAYS = 7
SHORT_LIVED_FRACTION = (0.25, 0.10)  # warning / critical; Caddy renueva con ~33 % restante, por debajo de 25 % la renovacion esta fallando


def tls_info(url):
    """(dias restantes, dias de vida total) del certificado hoja que presenta `url`. Valida cadena y hostname con el almacen del sistema."""
    target = urllib.parse.urlsplit(url)
    if target.scheme != "https":
        raise ValueError("HTTPS required")
    with socket.create_connection((target.hostname, target.port or 443), timeout=8) as sock:
        with ssl.create_default_context().wrap_socket(sock, server_hostname=target.hostname) as conn:
            cert = conn.getpeercert()
    expires = ssl.cert_time_to_seconds(cert["notAfter"])
    lifetime = (expires - ssl.cert_time_to_seconds(cert["notBefore"])) / 86400
    return (expires - time.time()) / 86400, lifetime


def tls_days(url):
    return tls_info(url)[0]


class Store:
    def __init__(self, path):
        self.path = str(path)
        with self.connect() as db:
            db.executescript("""
                PRAGMA journal_mode=WAL;
                CREATE TABLE IF NOT EXISTS state (key TEXT PRIMARY KEY, value TEXT);
                CREATE TABLE IF NOT EXISTS history (ts REAL, kind TEXT, data TEXT);
                CREATE TABLE IF NOT EXISTS oom (service TEXT PRIMARY KEY, ts REAL);
            """)

    @contextmanager
    def connect(self):
        db = sqlite3.connect(self.path, timeout=10)
        try:
            with db:
                yield db
        finally:
            db.close()

    def get(self, key, default=None):
        with self.connect() as db:
            row = db.execute("SELECT value FROM state WHERE key=?", (key,)).fetchone()
        return json.loads(row[0]) if row else default

    def put(self, key, value):
        with self.connect() as db:
            db.execute("INSERT OR REPLACE INTO state VALUES (?,?)", (key, json.dumps(value)))

    def record(self, kind, value, now):
        with self.connect() as db:
            db.execute("INSERT INTO history VALUES (?,?,?)", (now, kind, json.dumps(value)))

    def latch_oom(self, service, now):
        with self.connect() as db:
            db.execute("INSERT OR REPLACE INTO oom VALUES (?,?)", (service, now))

    def ooms(self):
        with self.connect() as db:
            return dict(db.execute("SELECT service,ts FROM oom"))

    def prune(self, days, now):
        with self.connect() as db:
            db.execute("DELETE FROM history WHERE ts < ?", (now - days * 86400,))


def send(event):
    url = os.environ.get("BURY_MONITOR_WEBHOOK", "")
    if not url:
        return False
    headers = {"Content-Type": "application/json"}
    token = os.environ.get("BURY_MONITOR_TOKEN", "")
    if token:
        headers["Authorization"] = "Bearer " + token
    try:
        req = urllib.request.Request(url, json.dumps(event).encode(), headers=headers)
        with urllib.request.urlopen(req, timeout=8) as response:
            return 200 <= response.status < 300
    except Exception:
        return False


class Alerts:
    def __init__(self, store, cooldown=3600, deliver=send):
        self.store, self.cooldown, self.deliver = store, cooldown, deliver

    def update(self, signals, now):
        """Missing samples never resolve incidents; holds reset after a sampling gap."""
        for key, signal in signals.items():
            state = self.store.get("alert:" + key, {"active": "INFO", "since": {}})
            severity, hold = signal["severity"], signal.get("hold", 0)
            if now - state.get("sample", now) > 180:
                state["since"] = {}
            state["sample"] = now
            rank = {"INFO": 0, "WARNING": 1, "CRITICAL": 2}
            for level in ("WARNING", "CRITICAL"):
                if rank[severity] >= rank[level]:
                    state["since"].setdefault(level, now)
                else:
                    state["since"].pop(level, None)
            eligible = severity == "INFO" or now - state["since"][severity] >= hold
            changed = eligible and severity != state["active"]
            repeat = (signal.get("repeat", True) and eligible and severity != "INFO" and not state.get("pending")
                      and now - state.get("emitted", 0) >= self.cooldown)
            if changed or repeat:
                event = {"event_id": str(uuid.uuid4()), "key": key, "severity": severity,
                         "status": "resolved" if severity == "INFO" else "firing",
                         "time": now, "detail": signal["detail"]}
                state.update(active=severity, emitted=now)
                # Preserve firing + recovery during receiver outages. Bound queue growth.
                pending = state.setdefault("pending", [])
                if len(pending) >= 100:
                    pending.pop(1)  # preserve first incident and latest transitions; history retains all
                pending.append(event)
                self.store.record("alert", event, now)
            self.store.put("alert:" + key, state)
        with self.store.connect() as db:
            states = list(db.execute("SELECT key,value FROM state WHERE key LIKE 'alert:%'"))
        deliveries = 0
        failed = False
        for key, raw in states:
            state = json.loads(raw)
            if deliveries < 10 and state.get("pending") and now - state.get("retry", 0) >= 60:
                deliveries += 1
                state["retry"] = now
                self.store.put(key, state)
                if self.deliver(state["pending"][0]):
                    state["pending"].pop(0)
                else:
                    failed = True
                self.store.put(key, state)
        self.store.put("delivery.failed", failed)


def flag(value, default=True):
    """Interpreta `enabled` de la config: acepta bool y strings ("false", "0", "no", "off", "disabled" desactivan; "auto" se conserva)."""
    if isinstance(value, str):
        text = value.strip().lower()
        if text == "auto":
            return "auto"
        if text in ("", "false", "0", "no", "off", "disabled", "none", "null"):
            return False
        return True
    return default if value is None else bool(value)


class Collector:
    def __init__(self, config, store):
        self.cfg, self.store = config, store
        self.signals = {}

    def emit(self, key, severity, detail, hold=0, repeat=True):
        self.signals[key] = dict(severity=severity, detail=detail, hold=hold, repeat=repeat)

    def threshold(self, key, value, warning, critical, hold=0):
        self.emit(key, "CRITICAL" if value >= critical else "WARNING" if value >= warning else "INFO",
                  f"value={value:.2f}; warning={warning}; critical={critical}", hold)

    def tls_expiry(self, base, info=tls_info):
        remaining, lifetime = info(base)
        if lifetime <= 0:
            raise ValueError("certificate lifetime must be positive")  # safe() lo convierte en collector.tls CRITICAL
        if lifetime <= SHORT_LIVED_DAYS:
            fraction = remaining / lifetime
            warning, critical = SHORT_LIVED_FRACTION
            self.emit("tls.expiry", "CRITICAL" if fraction < critical else "WARNING" if fraction < warning else "INFO",
                      f"short-lived certificate: remaining={remaining:.2f}d of {lifetime:.2f}d ({fraction:.0%}); "
                      f"warning<{warning:.0%}; critical<{critical:.0%}")
        else:
            self.threshold("tls.expiry", -remaining, -21, -7)

    def safe(self, key, fn):
        try:
            fn()
            self.emit("collector." + key, "INFO", "sample OK")
        except Exception as exc:
            self.emit("collector." + key, "CRITICAL", "sample unavailable: " + type(exc).__name__)

    def containers(self):
        ids = command(["docker", "ps", "-aq", "--filter", "label=com.docker.compose.project=" + self.cfg["project"]]).split()
        # Select fields only: full inspect exposes Config.Env (credentials).
        template = ('{"id":{{json .Id}},"state":{{json .State.Status}},'
                    '"oom":{{json .State.OOMKilled}},"exit":{{json .State.ExitCode}},'
                    '"health":{{with (index .State "Health")}}{{json .Status}}{{else}}null{{end}},'
                    '"service":{{json (index .Config.Labels "com.docker.compose.service")}},'
                    '"restart":{{.RestartCount}},"cpus":{{.HostConfig.NanoCpus}},'
                    '"memory":{{.HostConfig.Memory}}}')
        rows = command(["docker", "inspect", "--format", template, *ids]) if ids else ""
        self.containers_by_service = {}
        for row in rows.splitlines():
            item = json.loads(row)
            if item["service"] in (*SERVICES, "migrate", "db-init"):
                self.containers_by_service[item["service"]] = item
        for svc in SERVICES:
            c = self.containers_by_service.get(svc, {})
            good = c.get("state") == "running" and c.get("health") not in ("unhealthy", "starting")
            self.emit("docker." + svc, "INFO" if good else "CRITICAL", f"{c.get('state', 'missing')}; health={c.get('health')}", 120)
            if not c:
                continue
            previous = self.store.get("container:" + svc, {})
            increased = c["restart"] > previous.get("restart", 0) if previous.get("id") == c["id"] else c["restart"] > 0
            last_restart = time.time() if increased else previous.get("last_restart", 0)
            restarts = [r for r in previous.get("restarts", []) if time.time() - r < 600]
            if increased:
                delta = c["restart"] - previous.get("restart", 0) if previous.get("id") == c["id"] else c["restart"]
                restarts.extend([time.time()] * min(delta, 100))
            self.emit("restart." + svc, "CRITICAL" if len(restarts) >= 3 else "WARNING" if time.time() - last_restart < 600 else "INFO",
                      f"RestartCount={c['restart']}; last increase={last_restart}")
            if c["oom"] and not (previous.get("id") == c["id"] and previous.get("oom")):
                self.store.latch_oom(svc, time.time())
            self.store.put("container:" + svc, {**c, "last_restart": last_restart, "restarts": restarts})
        for svc in ("migrate", "db-init"):
            c = self.containers_by_service.get(svc)
            if c:
                bad = c["state"] in ("exited", "dead") and c["exit"] != 0
                self.emit("deploy." + svc, "CRITICAL" if bad else "INFO", f"state={c['state']}; exit={c['exit']}")

    def resources(self):
        for svc, c in self.containers_by_service.items():
            if c["state"] in ("exited", "dead", "created"):
                self.emit("cpu." + svc, "INFO", "container not running")
                self.emit("ram." + svc, "INFO", "container not running")
        running = {c["id"]: svc for svc, c in self.containers_by_service.items() if c["state"] == "running"}
        if not running:
            return
        rows = command(["docker", "stats", "--no-stream", "--no-trunc", "--format", "{{json .}}", *running], 25)
        for line in rows.splitlines():
            row = json.loads(line)
            svc = running[row["ID"]]
            c = self.containers_by_service[svc]
            if not c["cpus"] or not c["memory"]:
                if svc != "db-init":
                    self.emit("limits." + svc, "WARNING", "CPU or RAM limit absent")
                continue
            self.emit("limits." + svc, "INFO", "limits present")
            cpu = float(row["CPUPerc"].rstrip("%")) / (c["cpus"] / 1e9)
            ram = float(row["MemPerc"].rstrip("%"))
            self.threshold("cpu." + svc, cpu, 80, 95, 300)
            self.threshold("ram." + svc, ram, 80 if svc != "db" else 85, 95, 180)

    def host_resources(self):
        cpu = list(map(int, Path("/proc/stat").read_text().splitlines()[0].split()[1:9]))
        current = [sum(cpu), cpu[3] + cpu[4]]
        previous = self.store.get("host.cpu")
        if previous and current[0] > previous[0]:
            busy = 100 * (1 - (current[1] - previous[1]) / (current[0] - previous[0]))
            self.threshold("cpu.host", busy, 80, 95, 300)
        self.store.put("host.cpu", current)
        mem = {line.split(":")[0]: int(line.split()[1]) for line in Path("/proc/meminfo").read_text().splitlines()}
        self.threshold("ram.host", 100 * (1 - mem["MemAvailable"] / mem["MemTotal"]), 80, 95, 180)

    def disks(self):
        root = command(["docker", "info", "--format", "{{.DockerRootDir}}"])
        volumes = command(["docker", "volume", "ls", "-q", "--filter", "label=com.docker.compose.project=" + self.cfg["project"]]).splitlines()
        mounts = []
        if volumes:
            mounts = command(["docker", "volume", "inspect", "--format", "{{.Mountpoint}}", *volumes]).splitlines()
        paths = list(dict.fromkeys([*self.cfg["disk_paths"], root, self.cfg["backup_dir"], *mounts]))
        # Un solo filesystem = una sola senal: `/`, DockerRootDir, BACKUP_DIR y los volumenes suelen compartir dispositivo y generaban ~9 alertas
        # identicas por el mismo disco lleno. Se conserva la PRIMERA ruta de cada dispositivo (el orden de configuracion manda); una ruta que no
        # se puede inspeccionar se conserva (que falle su colector es informacion).
        first, covered = {}, {}
        for path in list(paths):
            try:
                dev = os.stat(path).st_dev
            except OSError:
                continue
            if dev in first:
                covered.setdefault(first[dev], []).append(path); paths.remove(path)
            else:
                first[dev] = path
        for path in paths:
            def check(path=path):
                usage = shutil.disk_usage(path)
                pct, free = usage.used / usage.total * 100, usage.free / GIB
                # Los minimos libres en GiB estan pensados para discos grandes: en un volumen chico (un pendrive de 15 GB frente a un minimo de
                # 20 GiB) alertarian SIEMPRE. Se acotan al 20 % / 10 % de la capacidad; los umbrales por porcentaje de uso (70/90) no cambian.
                total_gib = usage.total / GIB
                low_warning = min(self.cfg["disk_free_warning_gib"], total_gib * 0.20)
                low_critical = min(self.cfg["disk_free_critical_gib"], total_gib * 0.10)
                severity = "CRITICAL" if pct >= 90 or free < low_critical else "WARNING" if pct >= 70 or free < low_warning else "INFO"
                shared = len(covered.get(path, []))
                self.emit("disk." + path, severity, f"used={pct:.1f}%; free={free:.1f} GiB; action={pct >= 85}" + (f"; same filesystem as {shared} other monitored path(s)" if shared else ""))
                self.emit("disk.action." + path, "WARNING" if pct >= 85 else "INFO",
                          f"action threshold 85%; used={pct:.1f}%; do not wait for 90%")
            self.safe("disk." + path, check)
        if self.slow:
            for path in [self.cfg["backup_dir"], *mounts]:
                def measure(path=path):
                    gib = int(command(["du", "-sx", "--block-size=1", path], 60).split()[0]) / GIB
                    self.threshold("volume." + path, gib, self.cfg["volume_warning_gib"], self.cfg["volume_critical_gib"])
                    self.growth("volume." + path, gib)
                self.safe("volume." + path, measure)

    def growth(self, key, gib):
        now = time.time()
        baseline = self.store.get("growth:" + key)
        if baseline and now - baseline[0] >= 3600:
            rate = (gib - baseline[1]) * 86400 / (now - baseline[0])
            self.threshold("growth." + key, rate, self.cfg["growth_warning_gib_day"], self.cfg["growth_warning_gib_day"] * 2)
        if not baseline or now - baseline[0] >= 86400:
            self.store.put("growth:" + key, [now, gib])

    def sql(self):
        dbname = self.cfg["database"]
        if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]{0,63}", dbname):
            raise ValueError("database identifier")
        cid = self.containers_by_service["db"]["id"]
        query = (f"SET NOCOUNT ON; USE [{dbname}]; "
                 "SELECT CAST(SERVERPROPERTY('Edition') AS nvarchar(100)), "
                 "SUM(CASE WHEN type=0 THEN CAST(size AS bigint) ELSE 0 END)*8.0/1024/1024, "
                 "SUM(CASE WHEN type=1 THEN CAST(size AS bigint) ELSE 0 END)*8.0/1024/1024 "
                 "FROM sys.database_files;")
        shell = 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -b -l 5 -t 10 -S localhost -U sa -h -1 -W -s "|" -Q "$0"'
        output = command(["docker", "exec", cid, "bash", "-c", shell, query], 20)
        row = next(line for line in output.splitlines() if "|" in line).split("|")
        edition, data, log = row[0], float(row[1]), float(row[2])
        self.emit("sql.connection", "INFO", "query OK")
        if "Express" in edition:
            self.threshold("sql.express", data / 10 * 100, 70, 85)
        self.threshold("sql.log", log, self.cfg["sql_log_warning_gib"], self.cfg["sql_log_critical_gib"])
        self.emit("sql.data", "INFO", f"allocated={data:.3f} GiB; log={log:.3f} GiB; edition={edition}")
        self.growth("sql.data", data)
        self.growth("sql.log", log)

    def backups(self):
        base = Path(self.cfg["backup_dir"]) / "monitor-status"
        now = time.time()
        for kind, windows in self.cfg["backup_windows"].items():
            try:
                status = json.loads((base / (kind + ".json")).read_text())
                age = now - float(status["time"])
                if age < -60 or status["exit"] != 0 or status.get("verified") is not True:
                    raise ValueError("unverified or future status")
                self.threshold("backup." + kind, age, *windows)
            except Exception:
                self.emit("backup." + kind, "CRITICAL", "verified success missing/failed/invalid")
        for mode in ("all", "full", "log", "files"):
            path = base / ("run-" + mode + ".json")
            if path.exists():
                def check(path=path, mode=mode):
                    status = json.loads(path.read_text())
                    self.emit("backup.run-" + mode, "INFO" if status["exit"] == 0 else "CRITICAL", f"exit={status['exit']}; at={status['time']}")
                self.safe("backup.run-" + mode, check)

    def restore_test(self, name="restore-test", cfg_key="restore_test", defaults=(8 * 86400, 10 * 86400)):
        """Prueba periodica con estado en monitor-status/<name>.json (escrito por restore_test_status de scripts/backup/lib.sh).
        Sirve para: restore-test (semanal: warning a los 8 dias sin exito verificado, critical a los 10), offsite-restore-test
        (restore DESDE la copia externa) y custody (verificacion de custodia de claves). Sin archivo: no se alerta durante la
        ventana normal previa a la primera ejecucion (se mide desde la primera observacion del monitor); pasada esa ventana, se
        alerta. El mensaje del estado ya viene sanitizado (sin secretos) y se recorta a 200 caracteres."""
        cfg = self.cfg.get(cfg_key, {})
        warning, critical = cfg.get("warning", defaults[0]), cfg.get("critical", defaults[1])
        now = time.time()
        path = Path(self.cfg["backup_dir"]) / "monitor-status" / (name + ".json")
        key = "backup." + name
        first_key = name.replace("-", "_") + ".first_seen"
        try:
            status = json.loads(path.read_text())
            attempt, exit_code = float(status["time"]), int(status["exit"])
            last_ok = status.get("last_success")
            last_ok = float(last_ok) if last_ok is not None else None
        except FileNotFoundError:
            first = self.store.get(first_key)
            if first is None:
                first = now
                self.store.put(first_key, first)
            self.threshold(key, now - first, warning, critical)
            self.signals[key]["detail"] = f"{name} never executed; " + self.signals[key]["detail"]
            return
        except Exception:
            self.emit(key, "CRITICAL", f"{name} status invalid")
            return
        if attempt - now > 60:
            self.emit(key, "CRITICAL", f"{name} status has future timestamp")
            return
        if exit_code != 0 or status.get("verified") is not True:
            message = str(status.get("message", ""))[:200]
            self.emit(key, "CRITICAL", f"last {name} FAILED: exit={exit_code}; at={attempt:.0f}; last_success={last_ok}; {message}")
            return
        self.threshold(key, now - (last_ok if last_ok is not None else attempt), warning, critical)

    def offsite_restore_test(self):
        """Restore DESDE la copia externa (restore-test.sh --offsite): prueba que lo subido se descarga, descifra (crypt vigente),
        coincide con su sha256 de origen y restaura. enabled: "auto" (default) = solo si ya hubo copia externa (existe
        monitor-status/offsite-sql.json); true/false fuerzan. Mensual por defecto: warning 35 dias, critical 45."""
        cfg = self.cfg.get("offsite_restore_test", {})
        enabled = flag(cfg.get("enabled", "auto"))
        if enabled == "auto":
            enabled = (Path(self.cfg["backup_dir"]) / "monitor-status" / "offsite-sql.json").exists()
        if enabled:
            self.restore_test("offsite-restore-test", "offsite_restore_test", (35 * 86400, 45 * 86400))

    def custody(self):
        """Verificacion de custodia de claves (check-custody.sh --> monitor-status/custody.json). Un FAIL de custodia es CRITICAL
        hasta que una corrida posterior pase; sin corridas recientes sube a warning/critical (semanal: 8 / 15 dias).
        enabled=false lo desactiva (p. ej. entornos sin copia externa)."""
        if flag(self.cfg.get("custody", {}).get("enabled", True)) is not False:
            self.restore_test("custody", "custody", (8 * 86400, 15 * 86400))

    def capacity(self):
        """Retencion POR CAPACIDAD de BACKUP_DIR (backup.sh / retention-capacity.sh --> monitor-status/capacity.json). Solo existe si hay limites
        configurados (BACKUP_MAX_TOTAL_GB / BACKUP_MIN_FREE_GB). exit != 0 = el limite no se puede cumplir ni conservando las cadenas minimas
        (DISCO INSUFICIENTE): CRITICAL inmediato hasta que una corrida posterior pase. Sin exito reciente sube a warning/critical (2 / 4 dias)."""
        path = Path(self.cfg["backup_dir"]) / "monitor-status" / "capacity.json"
        if path.exists() and flag(self.cfg.get("capacity", {}).get("enabled", True)) is not False:
            self.restore_test("capacity", "capacity", (2 * 86400, 4 * 86400))

    def removable_copy(self):
        """Copia al disco EXTRAIBLE (copy-removable.sh / backup.sh --> monitor-status/removable-copy.json). Existe solo si BACKUP_REMOVABLE_DIR esta
        definido. Un disco desconectado NO es critico de inmediato: se mide la antiguedad del ultimo exito verificado (copia "al dia"):
        warning 3 dias, critical 7 (configurable en removable_copy). El detalle trae el motivo de "atrasada" (sanitizado, sin rutas de credenciales)."""
        path = Path(self.cfg["backup_dir"]) / "monitor-status" / "removable-copy.json"
        if not path.exists() or flag(self.cfg.get("removable_copy", {}).get("enabled", True)) is False:
            return
        cfg = self.cfg.get("removable_copy", {})
        warning, critical = cfg.get("warning", 3 * 86400), cfg.get("critical", 7 * 86400)
        key = "backup.removable-copy"
        now = time.time()
        try:
            status = json.loads(path.read_text())
            attempt, exit_code = float(status["time"]), int(status["exit"])
            last_ok = status.get("last_success")
            last_ok = float(last_ok) if last_ok is not None else None
        except Exception:
            self.emit(key, "CRITICAL", "removable-copy status invalid")
            return
        if attempt - now > 60:
            self.emit(key, "CRITICAL", "removable-copy status has future timestamp")
            return
        self.threshold(key, now - (last_ok if last_ok is not None else attempt), warning, critical)
        if exit_code != 0 or status.get("verified") is not True:
            self.signals[key]["detail"] += f"; copia ATRASADA (ultimo intento exit={exit_code}, last_success={last_ok}): " + str(status.get("message", ""))[:200]

    def removable_verify(self):
        """Verificacion de la copia secundaria (verify-local-copy.sh --> monitor-status/removable-verify.json): montaje, cifrado activo, sha256 de cada
        archivo, antiguedad del ultimo full copiado y espacio. Existe solo si el verificador ya corrio (diario). Un fallo es CRITICAL de inmediato
        hasta que una corrida posterior pase; sin corridas recientes sube a warning/critical (2 / 4 dias). enabled=false lo desactiva."""
        path = Path(self.cfg["backup_dir"]) / "monitor-status" / "removable-verify.json"
        if path.exists() and flag(self.cfg.get("removable_verify", {}).get("enabled", True)) is not False:
            self.restore_test("removable-verify", "removable_verify", (2 * 86400, 4 * 86400))

    def power(self):
        """Alimentacion electrica y bateria del host (sysfs, solo lectura; no depende de Docker ni del ERP).

        power.ac: WARNING si el equipo funciona a bateria (sin fuente externa en linea, o bateria "Discharging" aunque la fuente figure
        conectada: cargador que no entrega) durante al menos `ac_hold_seconds` (filtra microcortes). Al volver la corriente se emite el
        evento "resolved" (= restablecimiento). power.battery: solo mientras funciona a bateria, WARNING <= `battery_warning` (30 %) y
        CRITICAL <= `battery_critical` (15 %). Ninguna de las dos se repite por tiempo: un evento por cada cambio de estado.
        `enabled` = "auto" (defecto): un equipo sin bateria ni fuente medible no emite nada; true lo exige (si no hay datos, el colector
        queda CRITICAL)."""
        cfg = self.cfg.get("power", {})
        mode = flag(cfg.get("enabled", "auto"), "auto")
        if mode is False:
            return
        root = Path(cfg.get("sysfs", "/sys/class/power_supply"))

        def read(path):
            try:
                return path.read_text().strip()
            except OSError:
                return ""

        mains, batteries = [], []
        for item in sorted(root.glob("*")) if root.is_dir() else []:
            kind = read(item / "type")
            if kind == "Mains":
                online = read(item / "online")
                if online not in ("0", "1"):
                    raise ValueError("mains supply without readable online state")
                mains.append(online == "1")
            elif kind == "Battery" and read(item / "scope") != "Device":  # excluye baterias de perifericos
                capacity = read(item / "capacity")
                if not capacity.isdigit():
                    raise ValueError("battery without readable capacity")
                batteries.append((int(capacity), read(item / "status") or "Unknown"))
        if not batteries:
            if mode == "auto":
                return  # sin bateria (servidor/VM): no hay nada que vigilar aca
            raise ValueError("no system battery found")
        on_battery = (bool(mains) and not any(mains)) or any(status == "Discharging" for _, status in batteries)
        # "Sin corriente externa" no se descarta por ausencia de datos: para dar la corriente por presente hace falta una fuente en
        # linea o un estado de bateria que lo confirme. Si no, la muestra falla (los incidentes abiertos se conservan).
        if not on_battery and not any(mains) and not all(status in ("Charging", "Full", "Not charging") for _, status in batteries):
            raise ValueError("indeterminate power state")
        capacity = min(value for value, _ in batteries)
        status = ",".join(status for _, status in batteries)
        source = "none" if not mains else "online" if any(mains) else "offline"
        detail = f"on_battery={on_battery}; battery={capacity}%; status={status}; mains={source}"
        self.emit("power.ac", "WARNING" if on_battery else "INFO", detail, cfg.get("ac_hold_seconds", 60), repeat=False)
        warning, critical = cfg.get("battery_warning", 30), cfg.get("battery_critical", 15)
        level = "INFO"
        if on_battery:
            level = "CRITICAL" if capacity <= critical else "WARNING" if capacity <= warning else "INFO"
        self.emit("power.battery", level, detail + f"; warning<={warning}%; critical<={critical}%", repeat=False)

    def firewall(self):
        """Vigilancia del firewall de los puertos publicados (bury-firewall-watch), leida de su archivo de estado (solo lectura).

        CRITICAL: reglas perdidas (incidente abierto hasta `bury-firewall ack <id>`), Docker detenido por seguridad, configuracion invalida,
        estado desconocido o latido vencido (la vigilancia no corre). WARNING: no pudo leer las reglas. `enabled` = "auto" (defecto): sin
        archivo de estado no emite nada (equipo sin la vigilancia); true la exige."""
        cfg = self.cfg.get("firewall", {})
        mode = flag(cfg.get("enabled", "auto"), "auto")
        if mode is False:
            return
        path = Path(cfg.get("state_file", "/var/lib/bury-firewall/estado"))
        if not path.exists():
            if mode != "auto":
                self.emit("firewall.watch", "CRITICAL", "sin archivo de estado: la vigilancia no esta instalada o no corre")
            return
        fields = dict(item.split("=", 1) for item in path.read_text().split() if "=" in item)   # contenido ilegible: colector CRITICAL
        age = time.time() - float(fields["latido"])
        state, incident = fields["estado"], fields.get("incidente", "-")
        if age > cfg.get("stale_seconds", 60) or incident != "-" or state not in ("ok", "docker-inactivo", "ilegible"):
            severity = "CRITICAL"
        else:
            severity = "WARNING" if state == "ilegible" else "INFO"
        self.emit("firewall.watch", severity, f"estado={state}; incidente={incident}; latido_hace={int(age)}s")

    def collect(self):
        self.signals = {}
        now = time.time()
        self.slow = now - self.store.get("slow", 0) >= self.cfg["slow_seconds"]
        base = self.cfg["base_url"].rstrip("/")
        with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
            results = list(pool.map(lambda path: http_ok(base + path, None if path == "/" else "Healthy"),
                                    ["/", "/health/live", "/health/ready"]))
        for key, ok in zip(("http.erp", "http.live", "http.ready"), results):
            self.emit(key, "INFO" if ok else "CRITICAL", f"HTTP 200={ok}; live={results[1]}; ready={results[2]}", 120)
        self.containers_by_service = {}
        self.safe("power", self.power)
        self.safe("firewall", self.firewall)
        self.safe("docker", self.containers)
        self.safe("resources", self.resources)
        self.safe("host", self.host_resources)
        self.safe("disks", self.disks)
        self.safe("backups", self.backups)
        self.safe("restore-test", self.restore_test)
        self.safe("offsite-restore-test", self.offsite_restore_test)
        self.safe("custody", self.custody)
        self.safe("capacity", self.capacity)
        self.safe("removable-copy", self.removable_copy)
        self.safe("removable-verify", self.removable_verify)
        if self.slow:
            self.safe("sql", self.sql)
            self.safe("tls", lambda: self.tls_expiry(base))
            self.store.put("slow", now)
        ooms = self.store.ooms()
        for svc in SERVICES:
            self.emit("oom." + svc, "CRITICAL" if svc in ooms else "INFO", f"latched OOM={ooms.get(svc)}; requires acknowledgement")
        self.emit("collector.events", "INFO" if self.store.get("events.connected", False) else "CRITICAL", "Docker OOM event stream")
        self.emit("collector.channel", "INFO" if os.environ.get("BURY_MONITOR_WEBHOOK") else "WARNING", "webhook configured=" + str(bool(os.environ.get("BURY_MONITOR_WEBHOOK"))))
        return self.signals


def event_stream(config, store, stop, processes):
    """Stream OOMs persistently; inspect alone loses OOM evidence after restart."""
    while not stop.is_set():
        store.put("events.connected", False)
        since = str(store.get("events.cursor", int(time.time()) - 60))
        args = ["docker", "events", "--since", since, "--filter", "type=container", "--filter", "event=oom",
                "--filter", "label=com.docker.compose.project=" + config["project"], "--format", "{{json .}}"]
        try:
            with subprocess.Popen(args, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, text=True) as proc:
                processes[:] = [proc]
                store.put("events.connected", True)
                for line in proc.stdout:
                    event = json.loads(line)
                    timestamp = event.get("timeNano", int(event.get("time", time.time()) * 1e9))
                    svc = event.get("Actor", {}).get("Attributes", {}).get("com.docker.compose.service")
                    if svc in SERVICES and timestamp > store.get("events.nano", 0):
                        store.latch_oom(svc, timestamp / 1e9)
                        store.record("oom", {"service": svc, "time": timestamp / 1e9}, time.time())
                    store.put("events.nano", timestamp)
                    store.put("events.cursor", timestamp // 1000000000)
                    if stop.is_set():
                        proc.terminate()
                        break
        except Exception:
            pass
        store.put("events.connected", False)
        stop.wait(10)


def heartbeat_url(raw, healthy, msg):
    """URL del ping de heartbeat segun el observador externo (BURY_MONITOR_HEARTBEAT_STYLE):
    `healthchecks` (defecto, el elegido en OP-09): Healthchecks.io y compatibles (ping URL; un fallo es el sufijo `/fail`; la ausencia
    de ping la detecta el servicio).
    `kuma`: Uptime Kuma Push, `?status=up|down&msg=...` (descartado como observador; se conserva por compatibilidad: declararlo explicito).
    La URL y su token nunca se imprimen."""
    parts = urllib.parse.urlsplit(raw)
    style = (os.environ.get("BURY_MONITOR_HEARTBEAT_STYLE") or "").strip().lower() or "healthchecks"
    if style == "healthchecks":
        path = parts.path.rstrip("/")
        return urllib.parse.urlunsplit(parts._replace(path=path if healthy else path + "/fail"))
    if style != "kuma":
        raise ValueError("BURY_MONITOR_HEARTBEAT_STYLE desconocido")
    query = dict(urllib.parse.parse_qsl(parts.query))
    query.update(status="up" if healthy else "down", msg=msg)
    return urllib.parse.urlunsplit(parts._replace(query=urllib.parse.urlencode(query)))


def test_channel(now=None, deliver=send, ping=http_ok):
    """Comprueba el canal de alertas SIN tocar el estado ni los umbrales: envia al receptor configurado un par de eventos
    sinteticos (key monitor.test, firing y luego resolved, severidad WARNING) y, si hay URL de heartbeat, un ping `up`.
    No imprime URLs ni tokens. Devuelve el codigo de salida: 0 todo entregado, 1 alguna entrega fallo, 2 sin webhook ni heartbeat configurados (el heartbeat solo tambien se prueba)."""
    now = time.time() if now is None else now
    report = {"webhook": "no configurado", "resolved": "no enviado", "heartbeat": "no configurado"}
    heartbeat = os.environ.get("BURY_MONITOR_HEARTBEAT")
    if not os.environ.get("BURY_MONITOR_WEBHOOK") and not heartbeat:
        print(json.dumps(report), flush=True)
        return 2
    ok = True
    if os.environ.get("BURY_MONITOR_WEBHOOK"):
        base = {"key": "monitor.test", "severity": "WARNING", "time": now}
        firing = deliver({**base, "event_id": str(uuid.uuid4()), "status": "firing", "detail": "prueba de canal: no es un incidente real"})
        resolved = deliver({**base, "event_id": str(uuid.uuid4()), "status": "resolved", "severity": "INFO", "detail": "prueba de canal: fin de la prueba"})
        report["webhook"] = "entregado" if firing else "FALLO"
        report["resolved"] = "entregado" if resolved else "FALLO"
        ok = bool(firing and resolved)
    heartbeat = os.environ.get("BURY_MONITOR_HEARTBEAT")
    if heartbeat:
        try:  # la excepcion de urllib puede incluir partes de la URL (token): nunca se imprime
            up = ping(heartbeat_url(heartbeat, True, "prueba de canal"))
        except Exception:
            up = False
        report["heartbeat"] = "entregado" if up else "FALLO"
        ok = ok and bool(up)
    print(json.dumps(report), flush=True)
    return 0 if ok else 1


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--config")
    parser.add_argument("--once", action="store_true")
    parser.add_argument("--ack-oom", choices=SERVICES)
    parser.add_argument("--test-channel", action="store_true",
                        help="envia eventos de prueba al webhook/heartbeat configurados y termina (0 ok, 1 fallo, 2 sin webhook)")
    args = parser.parse_args()
    if args.test_channel:
        raise SystemExit(test_channel())
    if not args.config:
        parser.error("--config es obligatorio")
    cfg = json.loads(Path(args.config).read_text(encoding="utf-8"))
    path = Path(cfg["state_dir"])
    path.mkdir(parents=True, exist_ok=True)
    store = Store(path / "monitor.sqlite")
    if args.ack_oom:
        with store.connect() as db:
            db.execute("DELETE FROM oom WHERE service=?", (args.ack_oom,))
        store.record("ack", {"service": args.ack_oom}, time.time())
        return
    # Linux process lock prevents two agents from advancing the incident state.
    import fcntl
    lock = (path / "agent.lock").open("w")
    fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
    stop = threading.Event()
    processes = []
    signal.signal(signal.SIGTERM, lambda *_: stop.set())
    signal.signal(signal.SIGINT, lambda *_: stop.set())
    thread = threading.Thread(target=event_stream, args=(cfg, store, stop, processes), daemon=True)
    thread.start()
    try:
        run_loop(cfg, store, stop, args.once)
    finally:
        stop.set()
        for proc in processes:
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=5)
        thread.join(timeout=5)
        lock.close()


def run_loop(cfg, store, stop, once):
    collector, alerts = Collector(cfg, store), Alerts(store, cfg["cooldown_seconds"])
    while not stop.is_set():
        start = time.monotonic()
        signals = collector.collect()
        now = time.time()
        alerts.update(signals, now)
        store.record("sample", signals, now)
        store.prune(cfg["retention_days"], now)
        store.put("last_sample", now)
        # Only a completed collection can heartbeat. Separate Kuma alerts cover host/agent loss.
        heartbeat = os.environ.get("BURY_MONITOR_HEARTBEAT")
        if heartbeat:
            # Push also reports delivery/collection trouble; URL and token never enter logs.
            unhealthy = store.get("delivery.failed", False) or any(
                key.startswith("collector.") and value["severity"] != "INFO" for key, value in signals.items())
            try:
                http_ok(heartbeat_url(heartbeat, not unhealthy, "collector requires attention" if unhealthy else "collection completed"))
            except ValueError:
                pass  # estilo invalido: sin ping (el observador lo vera como ausencia); la validacion ocurre en --test-channel
        print(json.dumps({"at": dt.datetime.now(dt.timezone.utc).isoformat(), "signals": len(signals),
                          "seconds": round(time.monotonic() - start, 2)}), flush=True)
        if once:
            break
        stop.wait(max(1, cfg["interval_seconds"] - (time.monotonic() - start)))



if __name__ == "__main__":
    main()
