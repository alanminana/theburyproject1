# Procedimientos: importar, reimportar y recuperar

Lo de este documento se probó solo sobre bases descartables, nunca sobre una base con datos reales. Antes de usarlo sobre una base real hace falta la autorización del propietario (DEC-14) y un respaldo verificado. Nunca se importa sobre la base actual con datos: el importador está pensado para una base recién creada.

Los comandos usan la DLL publicada del ERP (`TheBuryProyect.dll`) y la cadena de conexión de la configuración (`ConnectionStrings__DefaultConnection`). En local, el ERP se arranca con `scripts/iniciar-erp-local.ps1` (`docs/desarrollo-local.md`); el servidor se opera según `docs/operacion-servidor-ubuntu.md`, y la importación en él está en «En el servidor (Docker)».

## Antes de empezar

1. **Paquete verificado.** En la carpeta del paquete, corré `python scripts\verificar.py`. Tiene que terminar con «VERIFICACIÓN CORRECTA».
2. **Respaldo del paquete.** Hacé una copia cifrada en un medio local (README del paquete, «Privacidad y respaldo»). El paquete tiene datos personales: no se copia a nubes, conversores ni servicios en línea.
3. **Base nueva con las migraciones y los datos iniciales del ERP:** `dotnet TheBuryProyect.dll --migrate`. El importador se niega si faltan migraciones, si falta una alícuota de IVA que el paquete usa, si falta una marca sembrada que reutiliza (SAM, LG, WHI) o si falta el límite de crédito del puntaje 0.
4. **Condición fiscal por defecto de la empresa**, solo si la migración `ClienteCondicionIva` se va a aplicar sobre una base que ya tiene clientes. Revisala en Datos de la empresa antes de migrar.
   - Con ella se completa la condición frente al IVA de los clientes existentes, la misma que hasta ahora se imprimía para todos. Se aceptan CF o Consumidor final, RI o Responsable inscripto, Monotributista o Monotributo, y Exento.
   - Si está vacía o dice otra cosa, todos los clientes existentes quedarían «pendiente de determinar» y no se les podría facturar hasta completarla. Por eso el arranque y `--migrate` **no aplican la migración** en ese caso: se detienen con un mensaje que lo explica, sin modificar nada.
   - Para seguir, cargala en Configuración › Datos y documentos › Documentos › Más › Datos de la empresa › «Condición fiscal del cliente». Si el propietario decide dejarlos pendientes y completarlos uno por uno o con la planilla de Calidad de datos, habilitá `Database__AllowCondicionIvaPendiente=true` solo para esa ejecución.
   - En una base nueva para importar no hace falta: los clientes importados traen su propia condición.
5. **Grilla de límites de crédito.** En una instalación nueva se importa con los cupos en $0 (N-09 de [instalacion-definitiva.md](../instalacion-definitiva.md); decisión del propietario del 2026-11-22, confirmada el 2026-12-26).
   - El importador solo exige que exista la fila activa del puntaje 0 (`ImportadorMaestrosService`). No copia límites a los clientes: el cupo se calcula al vender, con la grilla vigente.
   - Los clientes activos entran con puntaje 0 (DEC-13). El puntaje sube por antigüedad a los 12 meses.
   - Al abrir el crédito, por pantalla (Clientes → «Límites por puntaje»), la escala provisoria es de $200.000 en los puntajes 0 a 5 (Q-20), así nadie pierde el cupo a los 12 meses.
   - La regla «no bajar» impide guardar la grilla sembrada tal como está (puntaje 0 en $200.000 y el resto en $0).
   - Es una regla existente: el importador no toca límites.

## Importación inicial

```powershell
$paquete = 'D:\ruta\al\paquete-importacion'
$sha = (Get-FileHash "$paquete\manifest.json" -Algorithm SHA256).Hash.ToLowerInvariant()

dotnet TheBuryProyect.dll --importar-maestros --paquete $paquete --modo validar
dotnet TheBuryProyect.dll --importar-maestros --paquete $paquete --modo simular --informe simular.json
dotnet TheBuryProyect.dll --importar-maestros --paquete $paquete --modo aplicar --base <nombre de la base> --confirmar $sha --informe aplicar.json
```

| Modo | Qué hace | Escribe |
|---|---|---|
| `validar` | Verifica el paquete y la base. En el paquete: formato, versión del contrato, sumas de control de todos los archivos, el `hash_funcional` del manifiesto recalculado a partir de ellos, archivos fuera del paquete, claves de origen repetidas y largos. En la base: migraciones al día y datos sembrados. No lee filas una por una: una fila fuera del contrato aparece recién al simular | No |
| `simular` | Hace toda la importación dentro de una transacción que se revierte al final. Informa lo que crearía, lo que rechazaría y las inconsistencias que quedarían | No |
| `aplicar` | Importa por lotes de 100. Exige `--base` igual al nombre de la base conectada y `--confirmar` igual al sha256 de `manifest.json` | Sí |

El orden es fijo:
1. categorías padre;
2. subcategorías;
3. marcas;
4. proveedores;
5. productos, con sus características;
6. clientes;
7. conciliación de inconsistencias contra `inconsistencias/esperadas.csv`.

El stock queda en 0, sin movimientos. No se importa ningún dato histórico: ni ventas, ni compras, ni saldos.

### Importar de a partes

`--entidades` elige qué parte del paquete se importa, con los nombres `categorias`, `subcategorias`, `marcas`, `proveedores`, `productos` y `clientes`, separados por coma. Sin la opción se importa todo. Por ejemplo, primero proveedores y clientes:

```powershell
dotnet TheBuryProyect.dll --importar-maestros --paquete $paquete --modo simular --entidades proveedores,clientes --informe simular.json
dotnet TheBuryProyect.dll --importar-maestros --paquete $paquete --modo aplicar --entidades proveedores,clientes --base <nombre de la base> --confirmar $sha --informe aplicar.json
```

- El orden de la lista no importa: se respeta el orden fijo de arriba.
- `subcategorias` necesita `categorias`, y `productos` necesita `categorias`, `subcategorias` y `marcas` en la misma corrida. Si falta alguna, no se importa nada. Incluir algo ya importado no cuesta nada: queda «sin cambios».
- Los datos sembrados se exigen solo para lo que se importa: las alícuotas, para los productos; las marcas sembradas, para las marcas; el límite del puntaje 0, para los clientes.
- Las inconsistencias se concilian solo con lo importado en la corrida.
- El resto entra después con **el mismo paquete**, en otra corrida con o sin `--entidades`. Lo ya importado aparece como «sin cambios». Si el paquete se regeneró con otra decisión, lo ya importado aparece como «origen modificado» y no se pisa; se corrige en el ERP o con la planilla de Calidad de datos.

### Cómo leer el informe

Por consola y en el `--informe` (JSON) sale, por entidad:
- filas del paquete;
- **creados**;
- **vinculados**: reutilizó un registro existente declarado en el paquete, como las marcas sembradas;
- **sin cambios**: ya estaba importado con el mismo `HashOrigen`;
- **origen modificado**: ya estaba importado, pero el paquete trae otro valor, y no se pisa;
- **conflictos**: un código o CUIT real ya usado por otro registro sin vínculo, y no se crea;
- **rechazados**: una regla del ERP no lo admite, como un CUIL repetido.

Además, hasta 50 claves de origen no importadas por entidad, con el motivo, y la comparación de inconsistencias por regla contra lo esperado. El informe no trae datos personales: solo claves de origen, códigos de regla y cantidades.

Cada corrida que aplica queda en `ImportacionLotes`, con su detalle por fila en `ImportacionLoteItems`. Lo creado lleva `CreatedBy = importacion:<lote>`.

### Después de importar

1. Verificá en el informe de `aplicar` que las cantidades coinciden con las de `manifest.json` → `cantidades` (normalizados por entidad).
2. Las localidades y provincias de los clientes se corrigen solas con la lista oficial en la hora siguiente, si la lista ya bajó (Q-44, [calidad-datos.md](calidad-datos.md), «Corrección automática»). Lo dudoso, como un partido escrito en lugar de la localidad, queda en Calidad de datos.
3. Abrí Configuración › Datos y documentos › «Calidad de datos». Ahí está lo que falta completar, filtrable por entidad, regla y gravedad. El procedimiento sigue en [calidad-datos.md](calidad-datos.md).
4. El paquete ya trae el costo (DEC-02, 2026-12-24: `PREC05` tal cual, con IVA). En una base importada con un paquete anterior, que
   dejaba el costo en 0, se carga con la planilla de productos (columna «Compra con IVA», que exige el permiso de aplicar precios) o desde el modal de edición del producto. En el modal, cargar el costo de un producto sin costo no cambia su precio de venta: se calcula la ganancia. El costo original del sistema anterior queda en `RegistrosOrigen.DatosOrigen`.

## Si `aplicar` se corta o falla

- Cada lote de 100 filas es una transacción. El lote que falló se revierte entero y la corrida se detiene: el lote de importación queda `Fallido` y el applock se libera. Lo mismo si se cancela la corrida (Ctrl+C).
- Una falla de la base (deadlock, conexión caída) siempre detiene la corrida, aunque haya ocurrido dentro del servicio que creaba la fila. Una fila que un servicio rechaza por una regla de negocio, en cambio, queda como «error» con su motivo, y la corrida sigue.
- **Volvé a correr el mismo `aplicar`.** Lo confirmado ya tiene su registro de origen y queda «sin cambios». Sigue desde el lote que falló, sin duplicar y sin dejar huérfanos.
- Si el error se repite, el informe dice la entidad y el mensaje. Corregí la causa (paquete o configuración del ERP), regenerá y verificá el paquete si hace falta, y volvé a correr `validar` → `simular` → `aplicar`.
- «Otra importación de maestros está en curso sobre esta base»: hay otra corrida con el applock tomado. Esperá a que termine. No se fuerza.

## Reimportar (paquete regenerado)

Se usa después de aplicar en el paquete una decisión nueva (README del paquete, «Aplicar una decisión nueva»).

1. `python scripts\generar.py` y `python scripts\verificar.py`. Los códigos ya asignados (PRD, CAT, MAR) no cambian; los registros nuevos toman el siguiente número de su secuencia.
2. `validar` → `simular` → `aplicar` sobre la misma base, con el sha256 del `manifest.json` nuevo.
3. Resultado esperado:
   - lo nuevo se crea;
   - lo igual queda «sin cambios»;
   - lo que cambió en el origen se informa como «origen modificado» y **no se pisa**: lo corregido en el ERP manda.
   - Una reimportación nunca cambia `Activo`, límites ni puntaje de crédito.

Para llevar al ERP un valor que cambió en el origen, se corrige en el ERP: con la ficha o con la planilla de Calidad de datos.

## Recuperar: recrear la base y volver a importar

Sirve cuando una base de prueba o de preparación quedó en mal estado antes de empezar a operar.

1. Respaldo verificado de la base, si tiene algo que conservar. Borrar o reemplazar una base real exige autorización específica del propietario.
2. Base nueva: `--migrate`, y después la grilla de crédito (ver «Antes de empezar»).
3. El mismo paquete: `validar` → `simular` → `aplicar`.

El resultado es el mismo: mismos códigos visibles (vienen del paquete, en `equivalencias/codigos-asignados.csv`), mismas relaciones y mismas claves de origen. Los Id internos pueden ser otros. Lo que se haya corregido en la base anterior no se recupera con el paquete: hay que volver a cargarlo, por ejemplo con las planillas de corrección descargadas antes.

Una vez que se empezó a operar (ventas, cobros, stock), recrear la base no es una recuperación: se pierde lo operado. En ese caso se corrige sobre la base viva.

## En el servidor (Docker)

Los comandos de arriba valen para Windows con la DLL. En el servidor Ubuntu (`docs/operacion-servidor-ubuntu.md`) el importador corre con la misma imagen del ERP, como un contenedor de una sola vez. Usa el servicio `app`: su usuario de base puede escribir datos. El de `migrate` solo puede cambiar el esquema. **Todavía no se probó en un servidor**: no hay uno instalado (INF-001). La primera vez se ensaya completo sobre una base descartable del mismo servidor.

### Llevar el paquete al servidor

El paquete tiene datos personales de clientes y proveedores. No viaja por email, chat, nube ni conversores en línea.

1. En la PC, `python scripts\verificar.py` dentro del paquete. Tiene que terminar con «VERIFICACIÓN CORRECTA».
2. Comprimirlo con 7-Zip en formato 7z, con cifrado AES-256 y «Cifrar nombres de archivo», y una contraseña de 20 caracteres o más guardada en el gestor de contraseñas. La contraseña nunca va junto con el archivo.
3. Anotar el sha256 del `.7z`: `Get-FileHash paquete.7z -Algorithm SHA256`.
4. Copiarlo al servidor por la red privada (Tailscale) con `scp`, o en el disco USB cifrado de los respaldos, a una carpeta que solo pueda leer root:

   ```bash
   sudo install -d -m 700 -o root -g root /srv/bury-importacion
   sudo sha256sum /srv/bury-importacion/paquete.7z          # igual al anotado en la PC
   sudo 7z x -o/srv/bury-importacion/paquete /srv/bury-importacion/paquete.7z
   sudo sha256sum /srv/bury-importacion/paquete/manifest.json
   ```

   La carpeta `/srv/bury-importacion` (700, de root) impide que otros usuarios del servidor lean el paquete. Adentro del contenedor se monta solo para lectura.

### Importar

Primero se instala y se arranca el ERP (`install.sh`). La grilla de límites de crédito se configura desde la pantalla, como en «Antes de empezar». Después se detiene la aplicación web para que nadie cargue datos durante la importación:

```bash
cd <carpeta del despliegue>
export ERP_IMAGE="$(cat .deploy-state/${COMPOSE_PROJECT_NAME:-theburyproject}/current-image)"
test -n "$ERP_IMAGE" && docker image inspect "$ERP_IMAGE" >/dev/null || echo "NO SEGUIR: falta ERP_IMAGE (§0 de operacion-servidor-ubuntu.md)"
docker compose stop app

P=/srv/bury-importacion/paquete
SHA="$(sudo sha256sum "$P/manifest.json" | cut -d' ' -f1)"
BASE="$(grep -E '^MSSQL_DATABASE=' .env | cut -d= -f2)"; BASE="${BASE:-TheBuryProjectDb}"
UID_APP="$(docker compose run --rm --no-deps --entrypoint id app -u)"
sudo install -d -m 700 -o "$UID_APP" /srv/bury-importacion/informes
imp() { docker compose run --rm --no-deps -v "$P:/paquete:ro" -v /srv/bury-importacion/informes:/informes app --importar-maestros --paquete /paquete "$@"; }

imp --modo validar
imp --modo simular --informe /informes/simular.json
imp --modo aplicar --base "$BASE" --confirmar "$SHA" --informe /informes/aplicar.json

docker compose start app
```

- `--no-deps` evita que `run` arranque `db-init` y `migrate`. La base tiene que estar en marcha, como queda después de la instalación.
- Lo que dice «Cómo leer el informe» y «Si `aplicar` se corta o falla» vale igual. Volver a correr `imp --modo aplicar …` sigue donde quedó.
- Los informes tienen claves de origen y mensajes por fila. Se tratan con el mismo cuidado que el paquete.

### Al terminar

1. Hacer el respaldo de la base recién importada (§3 de `operacion-servidor-ubuntu.md`) y probarlo.
2. Borrar del servidor el paquete descomprimido y los informes: `sudo rm -rf /srv/bury-importacion/paquete /srv/bury-importacion/informes`. El `.7z` cifrado queda en custodia del propietario, junto con los respaldos, para una reimportación o una auditoría.

## Lo que no se hace

- Importar sobre una base con operaciones o sobre la base actual con datos.
- Aplicar sin pasar antes por `validar` y `simular`.
- Editar a mano los CSV de `normalizados/`: el paquete se regenera con `generar.py` y se verifica con `verificar.py`. Un archivo tocado a mano no coincide con su suma de control, y regenerar `checksums.sha256` no alcanza: el `hash_funcional` del manifiesto ya no coincide, y el importador lo rechaza.
- Modificar la base MARTINEZ o su respaldo original: el paquete se genera desde una copia inmutable (`originales/`).
- Revertir la migración del CUIT provisional con proveedores importados: el índice anterior no admite el CUIT provisional repetido (ver [README.md](README.md#migraciones)).
