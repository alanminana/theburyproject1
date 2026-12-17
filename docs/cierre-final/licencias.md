# Licencias de terceros (C6)

Condiciones leídas en los sitios de los fabricantes el 2026-12-15. Criterios 11 y 12 aprobados por el propietario el 2026-12-15 ([criterios-operativos.md](criterios-operativos.md)): AutoMapper Community y QuestPDF Community. **Facturación anual máxima estimada: USD 200.000. Elegibilidad declarada por el propietario.**

No se compra nada, no se crea ninguna cuenta en nombre del propietario y ninguna clave entra al repositorio, a un chat, a un ticket ni a un documento.

## Resumen

| Biblioteca | Versión en `main` | Licencia | Condición del fabricante | ¿Cumple? | Qué falta |
|---|---|---|---|---|---|
| AutoMapper (Lucky Penny Software) | 16.3.0 | Community | Facturación anual bruta menor a USD 5.000.000; no haber recibido nunca más de USD 10.000.000 de capital externo; no ser un organismo de gobierno | Sí: elegibilidad confirmada por el propietario (facturación máxima estimada USD 200.000) | Registrarse, obtener la clave anual y cargarla en el servidor |
| QuestPDF | 2026.2.4 | Community (texto 3.0, vigente desde el 2026-07-06) | Facturación anual bruta menor a USD 1.000.000 en el último ejercicio cerrado, **sumando las empresas bajo control común**; no aplica a organismos públicos ni a empresas que cotizan en bolsa | Sí: elegibilidad confirmada por el propietario (USD 200.000, una quinta parte del tope) | Nada en el código ni en el servidor. Dejar asentada la autocertificación (paso 1) |

Ninguna de las dos necesita conexión a internet para validar la licencia ni limita funciones.

Fuentes: [automapper.io](https://automapper.io/) (precios y requisitos), [FAQ de Lucky Penny](https://luckypennysoftware.com/faq), [configuración de la clave](https://docs.automapper.io/en/latest/License-configuration.html); [licencia Community de QuestPDF](https://www.questpdf.com/license/community.html), [guía de la licencia](https://www.questpdf.com/license/guide.html), [configuración](https://www.questpdf.com/license/configuration.html), [precios](https://www.questpdf.com/pricing.html).

## 1. Confirmaciones del propietario (una vez por año)

Marcar y conservar esta lista con la fecha. No hace falta enviarla a nadie.

- [x] Facturación anual bruta inferior a USD 1.000.000, sumando todas las empresas bajo control común (QuestPDF), e inferior a USD 5.000.000 (AutoMapper). Confirmado el 2026-12-15: máximo estimado USD 200.000.
- [x] Elegibilidad Community de AutoMapper y QuestPDF (capital externo y tipo de entidad incluidos). Confirmada por el propietario el 2026-12-15.

Repetir la confirmación al cerrar cada ejercicio.

Para pasar pesos a dólares, QuestPDF pide usar un tipo de cambio promedio de una fuente oficial. Una empresa nueva usa una estimación de buena fe.

## 2. AutoMapper: obtener la clave

La licencia Community es de autoservicio: no hay aprobación, pero hay que registrarse para recibir la clave. La clave dura 12 meses.

1. Entrar a <https://luckypennysoftware.com/community> y elegir «Register here». Usar un correo de la empresa que se vaya a conservar: la renovación se gestiona desde esa cuenta.
2. Declarar que se cumplen los requisitos del paso 1.
3. Copiar la clave desde <https://luckypennysoftware.com/account>.
4. Guardarla en el gestor de contraseñas, junto con los demás secretos del servidor ([secretos-produccion.md](../secretos-produccion.md)). Anotar la fecha de vencimiento y poner un recordatorio un mes antes.

## 3. AutoMapper: cargar la clave en el servidor

Se hace dentro de la ventana de despliegue ([preparacion-produccion.md](preparacion-produccion.md), lista de producción: se carga en el paso PR-11, con `app` detenida, y se verifica en el PR-16), porque el despliegue recrea el contenedor `app` y con eso la toma. Desarrollo, CI y la previsualización no la necesitan.

1. En el clon de la instalación, editar el `.env` del proyecto de producción con un editor (no con `echo`, que deja la clave en el historial). Debe tener permisos `600`.
2. Dejar estas dos líneas:

   ```
   AUTOMAPPER_LICENSE_MODE=community
   AUTOMAPPER_LICENSE_KEY=<la clave, sin comillas>
   ```

   `community` describe la licencia real. Con ese valor el preflight no exige la clave, pero avisa (`WARN`) si falta; con el valor vacío (licencia comercial) la exige. Las dos variantes aceptan una clave cargada.
3. Desplegar como indica la lista de producción. `Program.cs` lee `AUTOMAPPER_LICENSE_KEY`, la asigna a `cfg.LicenseKey` y construye AutoMapper al iniciar, así que la licencia se valida en el arranque y no con la primera página que lo usa. La clave nunca se escribe en el log.
4. Verificar, sin mostrar variables de entorno:

   ```bash
   docker compose --env-file "$ENVF" -p "$PROY" logs app --since 15m | grep -i -E 'luckypenny|license'
   ```

   Correcto: **una** línea `info` «You have a valid license key for the Lucky Penny software … edition. The license expires on …», con el producto y la edición de la clave: anotar esa fecha como vencimiento. La categoría `LuckyPennySoftware.AutoMapper.License` está en `Information` en `appsettings.json` para que esa línea se escriba; los detalles de la clave van en `Debug` y no se registran.

   Incorrecto, y la aplicación funciona igual en todos los casos ([secretos-produccion.md](../secretos-produccion.md), «Prueba negativa documentada»):

   - sin clave: `warn` «You do not have a valid license key…»;
   - clave mal copiada o cortada: `fail` «…appears to be incomplete or corrupted…»;
   - algo que no es una clave de Lucky Penny: `crit` «…is not a Lucky Penny Software license key…»;
   - ninguna línea de licencia: el contenedor no arrancó con esta versión o el log no cubre el arranque. Ampliar `--since` hasta el arranque de `app`.

   Lo de arriba se comprobó el 2026-12-16 con AutoMapper 16.3.0 y claves sintéticas: la clave no aparece en el log en ningún nivel, tampoco en `Debug` (pruebas `LicenciaAutoMapperArranqueHttpTests`). La línea de clave válida requiere una clave real: se comprueba en el primer despliegue con la clave.

Nunca usar `docker compose config`, `docker inspect` ni `env` para «ver si quedó»: imprimen la clave.

## 4. AutoMapper: renovación anual

- Un mes antes del vencimiento: entrar a la cuenta, confirmar otra vez los requisitos y copiar la clave nueva.
- Reemplazarla en el `.env` y recrear `app` en la siguiente ventana de mantenimiento (o con el próximo despliegue). Verificar como en el paso 3.4.
- Si vence sin renovar: hay 30 días de gracia con un aviso en el log; después el aviso pasa a error. La aplicación sigue funcionando igual.

## 5. QuestPDF: qué hacer

- Nada en el código: `LicenseType.Community` ya está fijado en los cuatro servicios que generan PDF (`ContratoVentaCreditoService`, `CotizacionPdfService`, `Documentos/DocumentoPdfService`, `ReporteService`).
- Nada en el servidor: no hay registro, clave ni marca de agua.
- La licencia es autocertificada: alcanza con la confirmación del paso 1, repetida al cerrar cada ejercicio.
- Obligaciones: no quitar los avisos de propiedad de la biblioteca y no usar su marca como si avalara el ERP. No exige mencionarla.

## 6. Si la empresa deja de cumplir

| Biblioteca | Cuándo | Qué hacer | Precio publicado (2026-12-15) |
|---|---|---|---|
| QuestPDF | Facturación consolidada de USD 1.000.000 o más | Hay 90 días de transición. Comprar la licencia Professional (una empresa) o Enterprise (empresas vinculadas) y cambiar `LicenseType.Community` por la licencia comprada en los cuatro servicios: es un cambio de código con su PR | Professional USD 1.999 + impuestos, perpetua con un año de actualizaciones; Enterprise USD 4.999 + impuestos |
| AutoMapper | Facturación de USD 5.000.000 o más, o capital externo mayor a USD 10.000.000 | Comprar una licencia paga, cargar su clave y dejar `AUTOMAPPER_LICENSE_MODE` vacío (el preflight pasa a exigir la clave) | Standard USD 499 por año (hasta 10 desarrolladores) |

Una fusión o adquisición puede terminar la elegibilidad de QuestPDF desde esa fecha.

## Estado

| Paso | Responsable | Estado |
|---|---|---|
| Condiciones leídas en los sitios oficiales | Equipo técnico | Hecho (2026-12-15) |
| Elegibilidad Community de las dos bibliotecas (facturación máxima estimada USD 200.000) | Propietario | Confirmada (2026-12-15) |
| Registro y clave de AutoMapper (paso 2) | Propietario | Pendiente |
| Desarrollo local sin clave, y carga opcional en user-secrets sin mostrarla ([desarrollo-local.md](../desarrollo-local.md), «AutoMapper») | Equipo técnico | Hecho (2026-12-16) |
| Clave cargada en producción (paso 3) | Operador, en la ventana de despliegue | Pendiente: requiere la autorización del despliegue |
| QuestPDF | — | Sin acción técnica pendiente |
