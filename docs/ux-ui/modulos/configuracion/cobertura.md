# Configuración: alcance y cobertura

> Matriz del **inicio** de la reevaluación integral (2026-12-31, `main` 2fddc6c3): lo que A3 (Playwright, 1366 y 1920)
> y A5 (Chrome DevTools, 390, 360, 768, zoom, foco y Lighthouse) pudieron ver **antes de los cambios**. Se exploró con
> el rol Administrador, sobre la base sintética de la instancia de pruebas y en solo lectura. El inventario completo está
> en [descubrimiento.md](descubrimiento.md) y las cifras, en [diagnostico.md](diagnostico.md).

## 1. Alcance (resumen de la matriz C-00 a C-34)

Clasificación: **A** propio, **B** compartido, **C** dependencia necesaria, **D** relacionado fuera de alcance, **E** posible obsoleto.

| Grupo | Interfaces | Clase |
|---|---|---|
| Entrada desde el menú de tu nombre (Inicio, desde T2) | C-00 | B |
| Ventas y cobros: Medios de pago, Envíos y armados, Rentabilidad | C-01 a C-03 | A |
| Dólar: Dólar de hoy, Ajustes, Precios en dólares, Historial | C-04 a C-07 | A |
| Conversiones: vista previa, detalle, recuperación | C-08 a C-10 | A |
| Precios en dólares por producto (lista y producto) | C-11 y C-12 | B (con Inventario) |
| Créditos y mora: Crédito personal, plantilla del contrato (activa, listado, editor), Sin confirmar, Mora, Recálculo de puntajes | C-13 a C-19 | A |
| Datos y documentos: Datos de cliente, Prefijos, Documentos (Plantillas, Reglas, Paquetes, Tipos y sus editores), Datos de la empresa, Variables | C-20 a C-31 | A |
| Calidad de datos: bandeja, corregir, corrección cargada | C-32 a C-34 | A |
| Acciones sin consumidor de Mora | E | E |

**Componentes que consume:** `_ModuloTabs`, `_EncabezadoConfiguracion`, `_BarraGuardado`, `_RechazoConfiguracion`, `erp-dialogo`, `erp-menu`, panel «Columnas», `_ConfirmModal`, `shared-ui.js` y las guías `AyudaConfiguracion` y `AyudaMoneda`.

## 2. Matriz de cobertura al inicio

Estados: **V** revisada en el navegador con datos de prueba · **NV** NO VALIDADA, con su motivo · **NA** NO APLICA, porque la base no tenía datos para mostrarla.

| Interfaz | C | Estado | Anchos y estados revisados | NV o NA y motivo |
|---|---|---|---|---|
| Entrada (menú de tu nombre) | 00 | V | 1366 y 1920, con el menú abierto; accesos indirectos: chip del dólar y tarjeta del Dashboard | Inicio todavía no existía. Entrada con otros permisos: NV, se usó un solo rol |
| Medios de pago | 01 | V | 1366 y 1920 con plegables abiertos y cerrados (Efectivo, Transferencia, Crédito personal); 390, 360 y 768; zoom 150 y 200 %; foco; Lighthouse | Medio con tarjetas y sus cuotas: NA, la base no tenía. Medio quitado y recuperable: no se vio |
| Envíos y armados | 02 | V | 1366 y 1920 con su plegable; 390, 360 y 768 | Guardar: NV, el rol no lo ofrece |
| Rentabilidad | 03 | V | 1366 y 1920; 390, 360 y 768 | Guardar: NV, el rol no lo ofrece |
| Dólar de hoy | 04 | V | 1366 y 1920; 390, 360 y 768; foco; Lighthouse; estado «No se pudo actualizar» | «Usar este valor» no se apretó (solo lectura) |
| Ajustes del dólar | 05 | V | 1366 y 1920; 390, 360 y 768 | — |
| Precios en dólares (sección) | 06 | V | 1366 y 1920 con plegables; 390, 360 y 768; estado «Los precios están en pesos» | Estado con precios en dólares: NA, la base estaba en pesos |
| Historial del dólar | 07 | V | 1366 y 1920 con plegables y panel «Columnas»; 390, 360 y 768 | — |
| Vista previa de una conversión | 08 | NV | — | Acceso denegado con el rol usado (activación y revaluación) |
| Detalle de una conversión | 09 | NA | — | Sin conversiones en la base |
| Recuperación de una conversión | 10 | NA | — | Sin conversiones en la base |
| Precios en dólares por producto | 11 | V | 1366 y 1920; 390, 360 y 768; Lighthouse | Solo el estado en pesos (aviso y «Volver»); la lista con precios: NA |
| Precio en dólares de un producto | 12 | V | 1366 y 1920 | Solo el estado en pesos; guardar: NV. Teléfono: no medido |
| Crédito personal | 13 | V | 1366 y 1920 con plegables abiertos y cerrados y el panel «Columnas» del atraso; 390, 360 y 768; zoom 200 %; foco; Lighthouse | «Agregar un plan» y «Cambiar» el recargo: NV, el rol no los ofrece |
| Plantilla del contrato (activa) | 14 | V | 1366 y 1920; 390, 360 y 768; Lighthouse | Estados Difiere y OtraPlantilla: no medidos. Guardar: NV |
| Listado de plantillas del contrato | 15 | V | 1366 y 1920 | Teléfono: no medido |
| Crear y editar plantilla del contrato | 16 | NV | — | Acceso denegado: pide `configuracion.update` |
| Ventas a crédito sin confirmar | 17 | V | 1366 y 1920; 390, 360 y 768 | Confirmar: NV, el rol no lo ofrece |
| Mora | 18 | V | 1366 y 1920; 390, 360 y 768; tarea hasta «Guardar cambios» | Guardar: no se apretó (solo lectura) |
| Recálculo de puntajes | 19 | NV | — | Acceso denegado con el rol usado, en todos los anchos |
| Datos de cliente | 20 | V | 1366 y 1920; 390, 360 y 768 | Guardar: NV, el rol no lo ofrece |
| Prefijos | 21 | V | 1366 y 1920; 390, 360 y 768 | Guardar: NV, el rol no lo ofrece |
| Plantillas de documentos | 22 | V | 1366 y 1920 con los «Más» de sección y de fila y «Columnas»; 390, 360 y 768; zoom 200 %; Lighthouse | Vista previa: NV, la exploración bloqueó su pedido |
| Editar plantilla de documento | 23 | V | 1366 y 1920 con plegables, «Insertar dato» y «Formato»; 390, 360 y 768; zoom 200 % | Vista previa en vivo: NV, por el mismo bloqueo |
| Reglas · Editar regla | 24, 25 | V | 1366 y 1920 con plegables y menús | Teléfono: no medido |
| Paquetes · Editar paquete | 26, 27 | V | 1366 y 1920 con plegables y «Más» | Teléfono: no medido |
| Tipos · Editar tipo | 28, 29 | V | 1366 y 1920 con plegables y «Más» | Teléfono: no medido |
| Datos de la empresa | 30 | V | 1366 y 1920 con plegables; 390, 360 y 768; zoom 200 % | Guardar: no se apretó |
| Variables | 31 | V | 1366 y 1920 con plegables abiertos y cerrados | Teléfono: no medido |
| Calidad de datos | 32 | V | 1366 y 1920 con «Más filtros», «Importar / Exportar» y «Más»; 390, 360 y 768 | Sus acciones no se ejecutaron (solo lectura) |
| Corregir con una planilla | 33 | V | 1366 y 1920 | Subir una planilla: NV. Teléfono: no medido |
| Corrección cargada | 34 | NA | — | Sin correcciones en la base |

## 3. Ventanas, menús y plegables

| Superficie | Estado | Detalle | NV y motivo |
|---|---|---|---|
| «Cargar el dólar a mano» | V | 1366, 1920, 390 y 360; zoom 150 y 200 % | — |
| Ventanas de edición: 3 de Medios, 2 de Ajustes, la de aplicación de Precios en dólares y 7 de Crédito personal | NV | — | No se ven con el rol usado (solo lectura) |
| «Revisar el valor» del dólar | NV | — | No se abrió en la exploración |
| Vista previa de documentos | NV | — | La exploración bloqueó su pedido |
| Confirmación común (`_ConfirmModal`) | V | 390, sobre Medios: medidas y contraste | Otros anchos: no medidos |
| 8 menús `popover` | V | 1366 y 1920 | — |
| Panel «Columnas» (compartido) | V | 1366 y 1920 en Historial, Crédito personal y Plantillas | — |
| Plegables | V | Abiertos y cerrados en Medios, Envíos, Precios en dólares, Historial, Crédito personal, el editor de plantillas, Reglas, Editar regla, Editar paquete, Editar tipo, Datos de la empresa y Variables | Los de C-08, los de las ventanas y el de medios quitados: no se vieron |

## 4. Transversales

| Aspecto | Estado | Detalle |
|---|---|---|
| Teclado | V parcial | Foco y orden de tabulación en Medios, Crédito personal y Dólar de hoy (capturas a 1366): ningún elemento sin foco visible. Las demás pantallas: NV |
| Lector de pantalla | NV | No probado |
| Roles | NV parcial | Solo Administrador. Faltan SuperAdmin (escritura), Gerente (entrada sin `configuracion.view`) y Vendedor (sin acceso) |
| Zoom | V parcial | 150 %: Medios y la ventana del dólar. 200 %: Medios, la ventana, Crédito personal, Plantillas, Datos de la empresa y el editor de plantillas |
| Modo dólar | NA | La base estaba en pesos |
| Lighthouse | V | 6 pantallas: Medios, Dólar de hoy, Crédito personal, Plantillas, Plantilla del contrato y Precios en dólares por producto |

## Cobertura al cierre

Se completa en validacion.md al cerrar cada PR.
