# Compatibilidad entre la aplicación y el esquema de la base

La aplicación comprueba al arrancar que el historial `__EFMigrationsHistory` coincida con las migraciones de su ensamblado. La
comprobación es independiente de `Database:InitializeOnStartup`, hace solo lecturas (funciona con el login sin DDL) y **nunca migra**.
Código: `Data/Esquema/`.

## Qué es compatible

| Situación | Resultado |
|---|---|
| Historial igual al código | Atiende |
| Migraciones del código sin aplicar (pendientes) | Bloqueada |
| Migraciones en la base que el código no conoce (desconocidas) | Bloqueada, salvo tolerancia explícita |
| Base con o sin tablas pero sin historial | Bloqueada |
| Base inaccesible o historial ilegible | Bloqueada, se reintenta cada 10 s |

**Alcance:** se compara el historial, no el esquema físico. Una columna borrada a mano o un DDL parcial sin registrar no se detectan.

## Qué pasa cuando está bloqueada

- `/health/live` responde 200 y `/health/ready` 503 (el `HEALTHCHECK` de Docker y el gate de `deploy.sh` fallan).
- Cualquier otra ruta responde 503 con un texto genérico. No se publican nombres de migraciones, servidor ni errores.
- Los servicios de fondo no se construyen ni arrancan, y no se siembran datos.
- El detalle va al log, una vez por problema: `ESQUEMA INCOMPATIBLE: ...` (nivel Critical).
- El proceso no termina: si la base vuelve o `--migrate` la actualiza, se habilita solo, sin reiniciar.

Se mantienen los cortes anteriores con `exit 1`: inicialización activada con la base inaccesible, o con migraciones pendientes sin
autorizar (`MigracionesGuard`). `--migrate` y `--configurar-documentos` fallan con `exit 1`, sin escribir, si la base es más nueva.

Una vez compatible, el proceso **no vuelve a comprobar** hasta reiniciarse. Es intencional: en un despliegue la versión anterior sigue
atendiendo mientras `migrate` de la nueva actualiza la base. Consecuencias: las migraciones deben seguir siendo compatibles con la versión
anterior (`deploy-rollback.md` §14-15), y después de restaurar una base hay que reiniciar la aplicación.

## Rollback de imagen

Decisión (Q-29 del cierre integral, 2026-12-25, `docs/cierre-final/decisiones-cierre-integral.md`): `ERP_MIGRACIONES_TOLERADAS` queda vacía por
defecto y se usa solo durante un rollback planificado, con la lista exacta de las migraciones posteriores, que deben ser aditivas.

Una imagen **que incluya este control**, levantada sobre una base más nueva, queda bloqueada aunque el cambio sea de categoría A. Las
imágenes anteriores a este control no cambian de comportamiento.

Para volver atrás de forma deliberada, nombrar cada migración posterior (nunca hay comodines y las pendientes no se toleran):

```
Database__MigracionesPosterioresToleradas=<id1>,<id2>
```

Los ids salen del log de la aplicación bloqueada o de la tabla `__EFMigrationsHistory`. Quitar la variable al volver a la versión nueva.

`docker-compose.yml` la pasa a `app` y a `migrate` desde `ERP_MIGRACIONES_TOLERADAS` (en `.env` o en el entorno). Vacía, que es el valor
por defecto, no tolera ninguna.

Alternativas descartadas: tolerar por defecto las desconocidas (el código viejo escribiría sobre un esquema que no conoce) y un interruptor
general que apague el control (queda puesto y deja de proteger).

### Ensayo de vuelta atrás del 2026-12-25 (Docker local, 169 → 164 → 169)

Pila descartable propia: un SQL Server 2022 Express (la imagen fijada en `docker-compose.yml`), con la base vacía, y dos imágenes de la
app construidas para el ensayo: 164 desde `03328098` (#433) y 169 desde la rama de la ola 1. La app corre en `Production` con un login
SQL propio, porque `ProductionSecrets` rechaza `ErpDb:User=sa`. El ensayo creó todos sus contenedores y su red y los borró al terminar.

| Paso | `migrate` | App (`/health/live`, `/health/ready`, login) |
|---|---|---|
| 1. Imagen 169 sobre la base vacía | exit 0, 169 migraciones | 200 / 200 / 200 |
| 2. Imagen 164 **sin** tolerancia | exit 1: «esquema incompatible (5 en la base que este código no conoce: …)» | 200 / **503** / 503, y el log crítico «ESQUEMA INCOMPATIBLE» |
| 3. Imagen 164 con las 5 posteriores en `Database__MigracionesPosterioresToleradas` | exit 0, sin cambios (169) | 200 / 200 / 200, y el aviso «Esquema aceptado por configuración: 5 posterior(es) tolerada(s)» |
| 4. Vuelta a la imagen 169, sin tolerancia | exit 0, sin cambios | 200 / 200 / 200 |

Al final, `DBCC CHECKDB` no informó errores. `rollback.sh` no ejecuta `migrate`, y para la app comprueba lo mismo que el ensayo:
`/health/live`, `/health/ready` y el login con 200. Por eso, sin la variable, la vuelta atrás falla en esa comprobación (paso 2) y con
la lista exacta de las migraciones la pasa (paso 3). Las dos imágenes declaran `com.theburyproject.dolares.soporte=2`, así que la guarda de
dólares (A10) no impide la vuelta.

Las cinco migraciones entre 164 y 169 son de categoría A, así que el código 164 puede escribir sobre el esquema 169:

- las columnas nuevas aceptan nulos (`TipoDocumento*`, `TiempoTrabajo`), salvo `Clientes.CondicionIva`, que es NOT NULL con DEFAULT 9;
- `DniClienteLibre` ya aceptaba nulos y solo creció de 8 a 20 caracteres;
- el índice único de `Proveedores.Cuit` ahora excluye el CUIT provisional, una restricción menor;
- `ImportacionLotes` e `InconsistenciasDatos` son tablas nuevas que 164 no usa.

Mientras la app sea 164 no se pueden cargar importaciones ni planillas ni revisar la calidad de datos. Además, cada cliente que se dé de
alta queda con `CondicionIva = 9` (`PendienteDeterminar`): al volver a 169, esos clientes no permiten emitir un comprobante fiscal hasta
completar la condición. Después de una vuelta atrás que haya durado, buscarlos (`SELECT Id FROM Clientes WHERE CondicionIva = 9`) y
completarlos.

## Ensayo de actualización sobre un clon

```powershell
dotnet build TheBuryProyect.csproj
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\qa\ensayo-actualizacion-esquema.ps1
```

El script hace `BACKUP ... WITH COPY_ONLY` de la base de origen (solo lectura), restaura un clon `T2Esq_Ensayo_*`, apunta la aplicación al
clon con `ASPNETCORE_ENVIRONMENT=Staging` (no carga user-secrets) y al terminar borra clon y `.bak`.
La comprobación de que `--migrate` falla sin `Database__AllowDolarizacionFase4` solo corre si la fase 4 sigue pendiente en el origen; si ya
está aplicada, el ensayo la informa como «NO APLICA» y migra sin esa habilitación.

### Resultado del 2026-12-25 (clon de `TheBuryProjectDb`, LocalDB, 164 → 169)

ENSAYO OK, con la fase 4 ya aplicada en el origen (el paso que espera la falla sin la habilitación quedó «NO APLICA»):

- clon atrasado: live 200, ready 503, login 503, sin migraciones aplicadas al arrancar;
- `--migrate` sin habilitaciones: exit 0, 164 → 169; repetido, sin cambios; CHECKDB sin errores;
- de 522 agregados (conteos y sumas), solo cambiaron los permisos sembrados: `AccionesModulo` 197 → 205, `ModulosSistema` 37 → 38 y
  `RolPermisos` 686 → 703;
- Dashboard y Ventas cargan, y el log no tiene errores.

Después, con los respaldos `respaldo-20261225-023154` (anterior) y `respaldo-20261225-023713` (posterior) probados con `-Accion Probar`, se
migró `TheBuryProjectDb` a 169: el lanzador verificó OK, `/health/ready` dio 200, y Dashboard, Ventas, Clientes, Catálogo, Calidad de datos,
Planillas y Ayuda cargaron sin errores en el log. La base quedó con los mismos conteos que el ensayo, más las 4 tablas nuevas de la importación.

### Resultado del 2026-12-11 (clon de `TheBuryProjectDb`, LocalDB)

| Comprobación | Resultado |
|---|---|
| Aplicación sobre el clon atrasado (137) | live 200, ready 503, login 503; no aplicó migraciones |
| `--migrate` sin `Database__AllowDolarizacionFase4` | exit 1, sin aplicar nada |
| `--migrate` con `Database__AllowDolarizacionFase4=true` | exit 0, 137 → 164, 0 pendientes; repetirlo no cambia nada |
| Conteos y sumas decimales (409 comparados) | 3 diferencias, las tres de los seeds de permisos: `ModulosSistema` 33 → 37, `AccionesModulo` 174 → 190, `RolPermisos` 625 → 661 |
| `DBCC CHECKDB` | sin errores |
| Dolarización | `CreditosEnDolaresHabilitados=0`, actualización y revaluación automáticas `0`, `PermiteDolares=0` en 13 planes |
| Fiscal | sin `Fiscal:CriterioV2Desde`; el clon no tiene ventas |
| Dashboard y Ventas con usuario QA del clon | HTTP 200, sin `fail`/`crit` en el log |
| Base de origen después | 137 migraciones |

Límite: la base de origen no tiene ventas, así que las pantallas se probaron sin datos operativos.

**Para actualizar una base real con datos** y anterior a la fase 4 de dolarización hace falta
`Database__AllowDolarizacionFase4=true` en `migrate`. `docker-compose.yml` no la pasa. Habilita solo el esquema, no la operación en dólares,
y requiere autorización del propietario y respaldo probado.

**Condición frente al IVA de los clientes** (`ClienteCondicionIva`): sobre una base con clientes, el arranque y `--migrate` se niegan a
aplicarla si la condición fiscal del cliente por defecto de la empresa está vacía o no se reconoce, porque todos quedarían «pendiente de
determinar» y sin poder facturarse. Se carga esa condición antes de migrar o, si el propietario decide dejarlos pendientes,
`Database__AllowCondicionIvaPendiente=true` en esa ejecución ([importacion-maestros/procedimientos.md](importacion-maestros/procedimientos.md)).

## Pruebas

- `Unit/CompatibilidadEsquemaTests`, `Integration/EsquemaIncompatibleHttpTests`: sin SQL Server.
- `Integration/CompatibilidadEsquemaSqlServerTests`: proceso real en Production con login sin DDL. Requiere `QA_ARRANQUE_SQL`
  (credenciales de administración a un SQL Server descartable en loopback).
