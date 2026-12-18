# Fase 6: matriz de aceptación y pruebas posteriores al despliegue

Procedimiento: [fase-6-procedimiento-produccion.md](fase-6-procedimiento-produccion.md). Estados: **VALIDADA** (ejecutada en pilas Docker descartables con SQL Server 2022 16.0.4295.3), **PENDIENTE** (necesita la notebook), **NO VALIDADA** (no se ejercitó).

## 1. Matriz de aceptación

Imágenes: instalada `1ba62e7a`; nueva construida desde `b20150eb` (los cambios posteriores de la PR son scripts, pruebas y documentación, no código de la aplicación).

| # | Criterio | Estado | Evidencia |
|---|---|---|---|
| 1 | La versión instalada funciona sobre su esquema (145) | VALIDADA | Recorridos P-07: 131/131 |
| 2 | Ningún dato se escribe entre el respaldo definitivo y la migración | VALIDADA | `escrituras.sh`: huella idéntica de 141 tablas; con una fila alterada por fuera, falla; con `app` arrancada a la fuerza, 503 (login deshabilitado) y `verificar` falla |
| 3 | Respaldo y restauración probada con la aplicación detenida | VALIDADA | `backup.sh all` no reinicia `app`; `restore-test.sh` exit 0 |
| 4 | Migración 145 → 163 autorizada (B-1) | VALIDADA | exit 0; preflight GO; el login sigue deshabilitado durante la migración |
| 5 | **Versión instalada sobre el esquema 163**: cobrar un crédito preexistente, punitorio, crédito nuevo, factura y cierre de caja | VALIDADA | `p07_credito_existente.py`: 18/18, sin errores SQL en el log |
| 6 | Versión nueva sobre los créditos creados antes | VALIDADA | Mismo recorrido: 18/18 |
| 7 | Circuito Vendedor → Cajero → Gerente | VALIDADA | `p07_circuito_roles.py`: 16/16, antes y después del cambio de permisos |
| 8 | Cambio de permisos y su rollback en SQL Server en contenedor | VALIDADA | §2 |
| 9 | Pantallas por rol a través de Caddy con TLS | VALIDADA | `verificar-post-despliegue.py`: administrador, gerente, cajero y vendedor sin fallas; con la lectura de `Ventas`, `Creditos` y `Clientes` denegada a la aplicación, detecta las fallas (también las que responden 200 con un aviso) |
| 10 | `deploy.sh` y `rollback.sh` | VALIDADA | exit 0 en ambos |
| 11 | La dolarización queda inactiva tras desplegar | VALIDADA | Modo pesos, actualización automática y créditos en dólares desactivados; 9 min en marcha sin cotizaciones ni consultas externas |
| 12 | Preflight y rendimiento en el equipo destino | PENDIENTE | A3 |
| 13 | Imagen instalada e historial real (145 esperadas) | PENDIENTE | A3 |
| 14 | Respaldos diarios y copia a la PC administradora funcionando otra vez | PENDIENTE | A3 |
| 15 | Operación posterior al despliegue en la notebook | PENDIENTE | §4, durante A6 |

## 2. Permisos: lo ensayado

`scripts/ops/permisos-circuito-venta.sh` (instalación Docker) usa el mismo modelo y las mismas marcas que `permisos-circuito-venta.ps1`.

| Paso | Resultado |
|---|---|
| `preflight` | Único cambio: quitar `ventas.invoice` a Vendedor (lo demás del modelo ya lo agrega el *seeder*) |
| `aplicar` sin token del día / sin respaldo full reciente | Rechazado (exit 2 / exit 3), sin cambios |
| `aplicar` y `verificar` | exit 0; cambia una sola fila |
| `aplicar` repetido | Sin cambios |
| `migrate` otra vez (*seeder*) | No revive el permiso revocado |
| `rollback.sh` de la imagen con los permisos aplicados | La versión anterior respeta la revocación: **volver la imagen no restaura permisos** |
| `rollback` de permisos | Base idéntica a la previa; repetido, rechazado |

## 3. Requisitos de configuración antes de operar

Sin esto el circuito aprobado **no funciona**, aunque el despliegue esté bien:

1. Existe al menos un usuario por rol: Vendedor, Cajero y Gerente.
2. **Cajero y Vendedor figuran en el padrón de la caja** (Caja → editar caja → usuarios). El Cajero solo abre las cajas de su padrón; el Vendedor prepara ventas en la caja que el Cajero abrió ese día.
3. El Cajero abre la caja antes de que el Vendedor cargue ventas.
4. Para crédito personal: tasa, límites, planes y versión de punitorios vigentes (si no estaban ya).

## 4. Pruebas posteriores al despliegue

### 4.1 Automáticas, de solo lectura (antes de operar)

Una vez por rol, con cuentas que ya hayan aceptado los términos:

```bash
# en el clon del servidor: install.sh ya dejó la CA pública en caddy-root-ca.crt
python3 scripts/deploy/verificar-post-despliegue.py --base https://<dominio>[:<puerto>] --ca caddy-root-ca.crt --usuario <cuenta>
```

Abre todo lo que ofrece el menú de esa cuenta, las pestañas de cada módulo y las pantallas de navegación, inventario, ventas, créditos, facturación y caja. Debe terminar en `OK`.

### 4.2 Con operaciones (las hace el personal)

Estas operaciones **quedan registradas en la base real**. Hacerlas con las primeras operaciones verdaderas del día; no cargar clientes ni ventas ficticias sin que el propietario lo decida. En el servidor definitivo son el paso N-27 de [instalacion-definitiva.md](../instalacion-definitiva.md).

Resultado = **OK**, **Falla** (captura, pasos y usuario) o **No aplica** (con el motivo). Una fila sin resultado queda pendiente.

| # | Área | Quién | Acción | Esperado | Resultado |
|---|---|---|---|---|---|
| P1 | Navegación | Cada rol | Recorrer el menú nuevo y volver atrás | Cada opción abre; no aparece nada sin permiso | |
| P2 | Inventario | Administrador | Abrir Catálogo, buscar un producto, ver movimientos y precios | Stock y precios iguales a los cargados | |
| P3 | Caja | Cajero | Abrir la caja con el fondo contado | Turno abierto | |
| P4 | Ventas | Vendedor | Cargar una venta | Queda sin confirmar; no hay botón de confirmar | |
| P5 | Ventas y facturación | Cajero | Desde la venta, **Confirmación** → confirmar y facturar | Factura emitida, cobro en la caja, stock descontado | |
| P6 | Créditos | Vendedor, Gerente, Cajero | Cargar un crédito; si queda pendiente, el Gerente marca cada razón y autoriza; el Cajero confirma | Cuotas generadas con las fechas pactadas. **No aplica** mientras el crédito esté cerrado (cupos en $0) | |
| P7 | Cobranza | Cajero | Cobrar una cuota | Saldo reducido, ingreso en caja, recibo si hay regla documental. **No aplica** sin créditos | |
| P8 | Caja | Cajero | Cerrar con el efectivo contado | Cierre sin diferencia | |
| P9 | Moneda | SuperAdmin | Abrir Configuración de moneda | Pesos; activación bloqueada con el motivo | |

Falla en P3, P5, P7 u P8: en una actualización, `rollback.sh` a la imagen anterior (ver procedimiento §8); en la instalación limpia (Ruta N), restaurar el punto de reversión N-26.

## 5. No validado

- Recibos y contratos con las plantillas y reglas documentales **reales** de la instalación (el ensayo usa las del *seed*).
- Impresión en los equipos del local.
- Integraciones externas desde la red de la notebook (Mercado Libre, consultas de crédito).
- El rechazo del verificador ante una cuenta que no aceptó los términos (está en el código, no se ejercitó).
