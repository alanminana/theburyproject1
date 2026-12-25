# Pruebas en dispositivos físicos (C2), antes de la puesta en producción

Decisión del propietario (2026-12-15): C2 se hace **antes** de producción, sobre la previsualización ([previsualizacion.md](previsualizacion.md)). Los resultados se anotan en [aceptacion-propietario.md](aceptacion-propietario.md), C2.

La previsualización es la instancia de pruebas, en el puerto 18787 ([sincronizacion-entornos.md](../sincronizacion-entornos.md), «Los dos entornos»). Cualquier dispositivo la abre por la dirección de ngrok, sin tocar la red (§0 de [aceptacion-propietario.md](aceptacion-propietario.md)).

Sin ngrok, la instancia escucha solo en `127.0.0.1`, y para que un celular llegue hay dos caminos. Ninguno cambia el código ni reinicia la instancia.

## 1. Conectar el dispositivo

### Camino A: Android por cable (no abre la red)

Sirve para cualquier Android con el cable USB. No cambia el firewall ni la red del equipo. `adb` ya está instalado en `C:\platform-tools\adb.exe`.

1. En el teléfono: Ajustes → Acerca del teléfono → tocar siete veces «Número de compilación»; después, Opciones de desarrollador → activar «Depuración por USB».
2. Conectar el cable y aceptar en el teléfono el aviso «¿Permitir la depuración por USB?».
3. En la PC:

   ```powershell
   C:\platform-tools\adb.exe devices                  # el teléfono figura como «device»
   C:\platform-tools\adb.exe reverse tcp:18787 tcp:18787
   ```

4. En Chrome del teléfono: `http://localhost:18787`.
5. Al terminar: `C:\platform-tools\adb.exe reverse --remove tcp:18787` y desactivar la depuración por USB.

### Camino B: red local, por unas horas (iPhone, iPad, Mac y Android sin cable)

**Requiere la autorización del propietario en el momento**, porque abre un puerto de esta PC a la red Wi-Fi. Se hace en una PowerShell **de administrador** y se deshace el mismo día.

1. La PC y los dispositivos en la misma Wi-Fi, y esa red con el perfil «Privada» en Windows (Configuración → Red e Internet → Wi-Fi → la red → Tipo de perfil de red).
2. Averiguar la IP de la PC en esa red:

   ```powershell
   Get-NetIPAddress -AddressFamily IPv4 -InterfaceAlias 'Wi-Fi*' | Select-Object IPAddress
   ```

3. Reenviar el puerto hacia la previsualización y permitirlo solo desde la red local:

   ```powershell
   $ip = '<IP de la PC>'
   netsh interface portproxy add v4tov4 listenaddress=$ip listenport=18787 connectaddress=127.0.0.1 connectport=18787
   New-NetFirewallRule -DisplayName 'TBP previsualizacion temporal' -Direction Inbound -Protocol TCP -LocalPort 18787 -RemoteAddress LocalSubnet -Profile Private -Action Allow
   ```

   El reenvío usa el servicio «Aplicación auxiliar IP» de Windows, que normalmente ya está en ejecución.
4. En el dispositivo: `http://<IP de la PC>:18787`.
5. Al terminar, el mismo día:

   ```powershell
   netsh interface portproxy delete v4tov4 listenaddress=$ip listenport=18787
   Remove-NetFirewallRule -DisplayName 'TBP previsualizacion temporal'
   netsh interface portproxy show all               # no debe listar nada
   ```

Qué tener en cuenta:

- Mientras esté abierto, cualquiera en la misma Wi-Fi puede llegar al login, y los usuarios de prueba tienen contraseñas conocidas. Por eso, solo en la red privada del local y por pocas horas. La base es sintética: no hay datos reales.
- Es HTTP, sin HTTPS: el navegador muestra «No seguro». Comprobado el 2026-12-15: la aplicación responde con una IP como dirección, sin redirigir a HTTPS, y su política de seguridad no fuerza HTTPS. Las cookies de sesión funcionan en HTTP en este modo.
- Lo único que exige conexión segura es copiar variables al portapapeles en las plantillas de contrato. Si no funciona por HTTP, no es un defecto.

## 2. Qué probar

Usuarios: `vendedor` / `Vendedor123!`, `cajero` / `Cajero123!`, `administrador` / `Admin123!`. En cada caso, probar con el teléfono en vertical y en horizontal.

Preparación, una vez: el turno del cajero se cerró en la aceptación preliminar. Con `cajero`, abrir un turno en «Caja Seed E2E PUN-ML10-G (cajero)» con un fondo. Si la caja no aparece para abrir, o el vendedor no puede preparar ventas en ella, el administrador los agrega al padrón de esa caja (Cajas → editar caja), como en producción ([fase-6-aceptacion.md](../dolarizacion/fase-6-aceptacion.md) §3).

| # | Caso | Pasos | Esperado |
|---|---|---|---|
| D-1 | Login y menú | Entrar como `vendedor`; abrir y cerrar el menú tocando; ir a Ventas y volver | El menú se abre y se cierra con el dedo; nada queda tapado; el botón de volver del teléfono funciona |
| D-2 | Venta del vendedor | Nueva venta: buscar «Notebook», cambiar la cantidad, cliente Ana Martinez, efectivo, guardar | El teclado numérico aparece en cantidades e importes; la venta queda preparada, sin botón de confirmar |
| D-3 | Confirmación del cajero | Entrar como `cajero`, con su turno abierto; confirmar y facturar la venta de D-2 | Se confirma y factura; el diálogo cabe en la pantalla y se cierra |
| D-4 | Cobro de cuota | Como `cajero`: Créditos → una cuota pendiente → cobrar por transferencia | El importe se carga con el teclado numérico; el recibo se lee completo |
| D-5 | Documento desde la cámara | Como `administrador`: Clientes → Isabel Roldan → Documentación → Subir documento → elegir la cámara del teléfono, sacar una foto y subirla | El selector ofrece cámara y galería; la foto se sube y se ve en el listado |
| D-6 | Tablas | Clientes y Ventas | La tabla se desplaza de costado sin mover toda la página; las acciones de cada fila se tocan sin errar |
| D-7 | Zoom y texto grande | Ampliar con dos dedos; subir el tamaño de letra del sistema | Se puede leer y operar; nada se superpone |
| D-8 | Ticket con foto | Botón flotante → reportar → adjuntar una foto | El ticket se crea con el adjunto; el botón no tapa acciones de la pantalla |
| D-9 | Presupuesto en PDF | Cotizador → guardar → descargar el PDF | El PDF se abre en el teléfono y se lee |
| D-10 | Cierre de caja | Como `cajero`: cerrar su turno con arqueo | El efectivo se carga con el teclado numérico; la diferencia se informa |

El movimiento en dólares a 390 px (B7 R10) no aplica mientras el dólar esté desactivado.

## 3. Matriz de dispositivos

| Dispositivo | Navegador | Conexión | Casos | Resultado |
|---|---|---|---|---|
| iPhone (iOS actual) | Safari | B | D-1 a D-10 | |
| Android | Chrome | A o B | D-1 a D-10 | |
| iPad o tableta | Safari o Chrome | B (o A si es Android) | D-1 a D-6, D-9, D-10; además Ventas, Cliente y Caja en horizontal | |
| Mac | Safari | B | Recorrido de escritorio de C1 | |
| PC con pantalla táctil, si hay | Edge o Chrome | B | D-1, D-3, D-6 y diálogos | |

Arrastrar y soltar (subir documentos en Cliente y en Documentos, simulador del Cotizador) se prueba en la Mac o en la PC táctil. En el teléfono se usa el botón de selección.

## 4. Antes y después

- Antes: comprobar que la previsualización responde (`scripts\previsualizacion-erp.ps1 -Accion Estado`). No hace falta reiniciarla.
- Los datos que se crean son sintéticos y quedan en la base de previsualización.
- Después: deshacer la conexión del camino usado y anotar los resultados en C2. Una falla se registra con captura, dispositivo, navegador y pasos.
- Con el servidor ya instalado, repetir solo D-1 en un teléfono, contra la dirección real con HTTPS (PR-21 de [preparacion-produccion.md](preparacion-produccion.md)).
