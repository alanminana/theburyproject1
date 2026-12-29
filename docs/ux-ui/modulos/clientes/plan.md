# Clientes: plan de rediseño

> Propuesta de la reevaluación integral (METODOLOGIA.MD §1.4), presentada al propietario el 2026-12-28. **Espera su aprobación: no se implementa nada antes.** Se apoya en el [diagnóstico](diagnostico.md); los ids P-xx son sus problemas y los CLI, CRE, MOR y DOC, las interfaces del [descubrimiento](descubrimiento.md).

## 1. Objetivo

Que la persona del mostrador resuelva lo diario sin salir de la ficha del cliente:
- cobrar;
- saber si puede venderle a crédito;
- ver qué debe y registrar una gestión de cobranza;
- revisar la documentación.

Todo con letra de 16 px, controles de 40 a 44 px y una sola manera de decir cada cosa.

**Principios:**
1. **Ningún cálculo cambia.** No cambian los POST ni las reglas de dinero, clientes o documentos. Lo funcional va en el bloque B, en tandas propias. Las lecturas nuevas y los pocos cambios de contrato que el rediseño necesita se declaran en §5.1, cada uno en su tanda y con su prueba. Por ejemplo: la respuesta de los POST de gestión de mora, las redirecciones y el destino del aviso de mora de la venta.
2. **Se reutiliza lo que ya aceptaste en Ventas e Inventario:** `.erp-dialogo`, `.erp-menu[popover]`, `erp-listado.js`, `erp-tabla-columnas.js`, `data-erp-cards`, `.erp-filtros-rapidos`, `data-tabs-teclado`, `.erp-campo`, `.erp-datos`, `.erp-encabezado`, `erp-legible`, `TheBury.formatCurrency`, `confirmAction`, `PlanillasMenu` y `CalidadDatosAviso`.
3. **Primero la acción en la pantalla donde está el usuario.** Después un menú, una sección desplegable o un panel lateral. Una pantalla nueva solo como último recurso.
4. **Cada función que se mueve dice dónde queda**, y nada se retira sin tu aprobación.

## 2. Decisiones del propietario (cada una con mi recomendación)

### Bloque A: antes de implementar

| # | Decisión | Recomendación | Por qué |
|---|---|---|---|
| A-1 | Escala tipográfica: **la vigente del ERP**, la de Ventas e Inventario, o **18 px de base** (METODOLOGIA §14.1). La vigente son los tokens `--erp-fs-*`: 13 en pastillas y encabezados de tabla, 14 en etiquetas de campo, ayudas y errores, 15 en celdas y 16 en texto, campos y botones, con controles de 40 y 44 px | **La vigente**, por medio de `erp-legible` en la raíz de cada pantalla | El problema real son los 12 a 14 px de hoy. Con 18 habría dos escalas en el ERP y se revisarían otra vez los módulos ya cerrados |
| A-2 | Llevar la ficha de mora a una solapa «Cobranza» de la ficha del cliente | **Sí**, en la tanda 6. La dirección vieja redirige a la solapa | Hoy hay dos fichas del mismo cliente con números distintos, y la de mora no cobra |
| A-3 | Dos vistas de «quién debe», en lugar de cuatro, cada una con su nombre | **Sí**. El Panel pasa a la bandeja. «En mora» de la cartera y Cuotas vencidas pasan al filtro «Con cuotas vencidas» de la cartera, que conserva «Imprimir o guardar PDF» | Hoy hay cuatro vistas con dos cifras distintas que no se explican |
| A-4 | Qué se llama «en mora». Hoy Créditos cuenta toda cuota vencida, en vivo. Mora cuenta solo las que pasaron los 3 días de gracia, porque trabaja sobre alertas: sin alerta no hay prioridad, ni promesa, ni acuerdo (`MoraController.cs:236, 347`) | **Mantener las dos definiciones y nombrarlas.** La bandeja: «En mora (pasados los 3 días de gracia)». La cartera: «Con cuotas vencidas». El importe de la bandeja se refresca al registrar un pago (B-17). La otra opción, que la bandeja lea las cuotas, es un cambio funcional: pide una consulta nueva y definir qué se hace con un cliente que todavía no tiene alerta | Resuelve la confusión sin tocar las reglas de mora ni las alertas |
| A-5 | Retirar «Riesgo» (nivel y porcentaje) del listado, los filtros, la ficha y la edición. Quedan la Aptitud y el Puntaje | **Sí**. El dato sigue en la base, y también el campo oculto del formulario, para que guardar no lo pise (`ClienteService.cs:347-351`). La exportación del listado (columna «Calificación») y los reportes lo siguen usando sin cambios | Vale lo mismo para todos los clientes y compite con otros cinco conceptos |
| A-6 | Dónde queda «Límites por puntaje», que hoy está en el listado y en la ficha. En Configuración › Crédito personal la misma tabla pide además `configuracion.update`, que por defecto solo tiene el SuperAdmin: llevarla solo allí se la quita al Administrador y al Gerente | **En un solo lugar: el menú «Más» del encabezado del listado.** Con el permiso de hoy (`clientes.managecreditlimits`) y el diálogo arreglado (etiquetas y foco). Se quita el botón de la ficha. Sin permiso de cambiarla, se sigue viendo en solo lectura | Es una regla global, no del cliente, y así nadie pierde la función |
| A-7 | Alta y edición en un solo formulario con secciones desplegables, en lugar de 5 pasos | **Sí**, con los mismos campos y el mismo POST | Es el patrón que aceptaste en Inventario; el error se ve donde está |
| A-8 | Documentación como listado plano con búsqueda, en lugar de agrupado por cliente | **Sí** | Elegir entre 247 clientes en un desplegable no escala; los documentos de cada cliente ya están en su ficha |
| A-9 | Pruebas que fijan la interfaz de hoy y que el rediseño cambia (lista por tanda en §9) | **Autorizar que se actualicen** en la tanda que las alcanza, conservando lo que protegen (etiquetas, permisos, rutas, `name`) y anotando el motivo | Sin eso no se pueden hacer el formulario único, la bandeja ni la ficha única (regla de contratos e2e) |
| A-10 | Registro de procesos como sección de Configuración de mora | **Sí**, con «Ejecutar proceso ahora» en el menú «Más» de la bandeja y con confirmación | Es información para soporte, no para el mostrador |
| A-11 | La configuración del crédito de una venta (CRE-14) es de Créditos, pero se usa dentro del flujo de Ventas que ya aceptaste | **Solo escala y textos** en la tanda 2: letra legible, sin «backend», el rótulo correcto del importe y la cantidad de cuotas como lista de las que valen. La estructura no se toca | Es la pantalla de letra más chica del módulo, pero rediseñarla es otra conversación con Ventas |
| A-12 | Los documentos del módulo (`docs/ux-ui/modulos/clientes/`) | **Versionarlos en la primera tanda**, revisados antes por datos personales, porque el repositorio es público | Quedan como fuente, igual que los de Inventario |

### Bloque B: funcional, en tandas aparte

Todo lo de este bloque existe hoy en el código; el rediseño no lo introduce. Cada punto se corrige en una tanda propia con pruebas, salvo los que digan otra cosa.

| # | Decisión | Recomendación |
|---|---|---|
| B-1 | El Gerente puede cobrar pero no abrir caja: nunca completa un cobro | **Darle permiso de abrir caja**, para que cobrar no dependa de una sola persona. Si preferís que no cobre, quitarle el permiso de cobrar, así no ve un botón que siempre falla |
| B-2 | El Cajero no puede cobrar un acuerdo de pago: el cobro pide permiso de gestionar la mora | **Que el cobro del acuerdo pida el permiso de cobrar**: es un cobro, no una gestión |
| B-3 | El Vendedor sube documentos pero no los verifica, así que la venta a crédito espera al Gerente o al Administrador | **Mantenerlo** (separación de funciones), y que la pantalla le diga «Queda pendiente de verificar». En la base de pruebas el Vendedor tiene ese permiso heredado de antes de la decisión P6; en una instalación nueva no lo recibe |
| B-4 | Los drawers de alta y edición muestran el sueldo y los datos del cónyuge con solo permiso de consulta | **Pedir el permiso de crear o editar.** Prioridad alta: son datos sensibles |
| B-5 | Registrar un contacto no saca la alerta de «Pendiente» | **Que pase a «En gestión»** |
| B-6 | Las promesas vencidas desaparecen de la ficha | **Mostrarlas como «Promesa no cumplida»** hasta que alguien las marque |
| B-7 | El acuerdo se crea sin vista previa ni límites a la vista | **Sumar una vista previa de solo lectura** de la cuota y el calendario, con los límites (máximo de cuotas, entrega mínima) que ya valida el servidor |
| B-8 | Adelantar solo permite la última cuota, de a una | **No por ahora**: es poco frecuente y cambia el cálculo |
| B-9 | El pago múltiple ya emite el mismo recibo que el individual, pero tiene menos garantías:<br>• no frena cuando el historial de punitorio de la cuota está incompleto, y el individual sí (`CreditoService.cs:1091-1100`);<br>• no tiene campo «Comprobante» y envía las observaciones vacías;<br>• no admite pagos parciales ni en dólares | **Antes de la tanda 2, que el pago múltiple frene igual que el individual cuando el historial está incompleto.** Es una garantía de dinero y va con su prueba. Lo parcial y en dólares sigue en «Pagar cuota». Sumar «Comprobante» es opcional: decidí si hace falta |
| B-10 | Aprobar y Rechazar crédito, para el estado «Solicitado» que nada produce, y las acciones sin interfaz: asignar límite, verificar todos, lotes y lecturas JSON | **Retirarlos en la purga**, salvo que quieras alguno con interfaz |
| B-11 | «Desactivar» de los marcados no revisa si el cliente debe | **Que no desactive a quien tiene créditos activos** y diga cuántos quedaron afuera, igual que la baja |
| B-12 | Documentación acepta .doc y .docx, que no se ven en pantalla, y dice «PDF, JPG o PNG» | **Aceptar solo PDF, JPG y PNG**, como ya dice la pantalla |
| B-13 | «Nueva venta» desde la ficha, con el cliente ya elegido: `Venta/Create` no lo recibe (`VentaController.cs:513`) | **Sí**: es la segunda acción más natural de la ficha |
| B-14 | Filtro «Con cuotas vencidas» en el listado de clientes | **Sí**. Es una consulta nueva de solo lectura, con su prueba |
| B-15 | El Cajero y el Contador ven los datos de crédito del cliente | **El Contador, sí. El Cajero, solo lo necesario para cobrar** (deuda, cuotas y aptitud), sin sueldo ni cónyuge |
| B-16 | Créditos y Documentación muestran solo el nombre de pila (P-08) | **Corregirlo en la tanda 1:** configurar `ClienteNombre` en los mapas de crédito y documento con el formato «Apellido, Nombre» del helper de la tanda 0. El mapa del resumen del cliente agrega « - DNI: …» y no sirve tal cual.<br>**Alcance:**<br>• la cartera y el panel del cliente;<br>• el orden de la cartera y de Documentación;<br>• las pantallas de Documentación, incluida la etiqueta de eliminar;<br>• la configuración del crédito de la venta, que es de Ventas.<br>**Riesgo:** medio, con una prueba de mapeo y las de esas pantallas |
| B-17 | El importe de Mora es una foto que se refresca recién cuando corre el proceso: un pago no se ve en la bandeja hasta la próxima corrida | **Refrescar la alerta del crédito al registrar un pago**, con el mismo cálculo que ya usa el proceso. Si en A-4 elegís que la bandeja lea las cuotas, deja de hacer falta |
| B-18 | «Con acuerdo» siempre da 0: nadie asigna el estado de gestión `AcuerdoActivo` | **Contar los acuerdos activos**, como ya hace la ficha (`MoraService.cs:1099`), en lugar de leer ese estado |
| B-19 | **Compartido.** Un importe mayor que 20.000.000 vuelve al valor anterior sin aviso, en todo el ERP (`input-rules.js`) | **Avisar junto al campo** «El importe máximo es $ 20.000.000», con el aviso que ese script ya usa para los importes ambiguos. Lo hace el coordinador, porque el componente es compartido |
| B-20 | El resumen de la configuración del crédito muestra $ 176,67 cuando las cuotas son de $ 176,66 y $ 176,74 (P-44) | **Confirmarlo en el armado del resumen** y mostrar la primera cuota real o el rango. No cambia el cálculo de las cuotas |

**Decisiones previas que se respetan:**
- el aviso de Calidad de datos como botón (#441) y el menú «Importar / Exportar» (#459);
- teléfonos con área y «000» ante la duda; localidades oficiales;
- los campos con error sin borde rojo;
- la guía del centro de ayuda después de aceptado el rediseño.

## 3. Alcance

**Entra:**
- las cuatro pestañas del menú Clientes, con sus pantallas, drawers, diálogos y menús propios (clase A del descubrimiento);
- la escala y los textos de la configuración del crédito de una venta (A-11);
- el panel «Cobrar», que reutiliza los endpoints del pago múltiple y el del cobro de acuerdos.

**Toca dos puntos de Ventas, declarados:**
- el destino del aviso de mora (`ValidacionVentaService.cs:415`);
- el nombre en la configuración del crédito (B-16).

**No entra:**
- el asistente de Ventas, el contrato y la recepción de dólares;
- Caja, Configuración (salvo recibir el registro de procesos, A-10) y Seguridad;
- reglas de dinero, mora, aptitud, teléfonos, localidades y archivos;
- el modo dólar, que no se pudo validar en esta base.

Los componentes compartidos que haga falta tocar los cambia el coordinador, en la tanda 0:
- `shared-components.css`;
- `input-rules.js`;
- el alto fijo de `input-erp`;
- el foco único.

## 4. Mapa de navegación

### 4.1 Actual (✗ = falta el enlace)

```
Menú lateral › Clientes   (Clientes · Créditos · Cobranza y mora · Documentación)

[Clientes] Listado
  ├─ Nuevo cliente ─▶ drawer en 5 pasos            Inicio ─▶ página Nuevo cliente
  ├─ Importar/Exportar · Calidad de datos · Límites por puntaje (en solo lectura sin permiso)
  ├─ nombre ─▶ Ficha del cliente
  ├─ «···» (recortado): Ver créditos · Editar ─▶ drawer · Dar de baja ─▶ página
  └─ Marcar varios ─▶ barra: Exportar · Desactivar · Dar de baja

Ficha del cliente   solapas: Resumen · Crédito · Documentación · Datos
  ├─ Editar perfil ─▶ página Editar ─▶ «Volver al legajo»
  ├─ Crédito › Últimos créditos › Ver ─▶ Detalle de crédito
  ├─ Crédito › Límites por puntaje (el mismo diálogo del listado)
  ├─ Documentación › Ver documento ─▶ descarga
  ├─ «Mora: N días» ─▶ (nada)                       ✗ Cobrar   ✗ Ficha de mora
  └─ Datos › Zona sensible › Dar de baja

[Créditos] Cartera · En mora
  ├─ cliente › desplegar › crédito › desplegar ─▶ Registrar pago (varias cuotas)
  ├─ número de crédito                               ✗ Detalle de crédito
  └─ En mora › Registrar pago ─▶ vuelve a Cartera

Detalle de crédito
  ├─ Pagar cuota · Pagar cuota vencida · Pagar (×cuota) ─▶ Pagar cuota ─▶ Resultado
  ├─ Adelantar ─▶ resultado                          ✗ Volver al crédito
  └─ Zona sensible › Cancelar

Cuotas vencidas                                      ✗ ningún enlace de entrada

[Cobranza y mora] Panel · Clientes en mora · Alertas · Registro de procesos
  ├─ Panel: indicadores ✗ sin enlace · Ejecutar proceso ahora (sin confirmar)
  ├─ Bandeja › Ver ficha ─▶ Ficha de mora
  │     ├─ Ver cliente ─▶ Ficha del cliente
  │     ├─ crédito                                   ✗ Detalle de crédito   ✗ Cobrar
  │     └─ Registrar contacto · promesa · acuerdo (columna derecha)
  └─ Alertas › Marcar leída · Resolver               ✗ Ficha del cliente
Venta › aviso de mora ─▶ Ficha de mora               (Vendedor: «Acceso denegado»)

[Documentación] Agrupado por cliente
  ├─ cliente ─▶ diálogo del cliente ─▶ 6 íconos por documento
  ├─ Ver ─▶ Detalle ─▶ «Ver perfil del cliente» · Reemplazar ─▶ página de subida
  └─ Subir Documento ─▶ página ─▶ «Volver al Cliente»
Venta a crédito sin documentación ─▶ Documentación del cliente (faltantes · «Volver a la venta»)
Venta › Ir a documentación ─▶ página de subida
```

### 4.2 Propuesto

```
Menú lateral › Clientes   (Clientes · Créditos · Cobranza y mora · Documentación)

[Clientes] Listado (búsqueda · Activos · Inactivos · Documentación pendiente · Todos · Más filtros)
  ├─ Nuevo cliente ─▶ formulario único (drawer)
  ├─ Más ▾ (encabezado): Límites por puntaje
  ├─ nombre ─▶ Ficha del cliente
  └─ Más ▾: Editar · Ver créditos · Subir documento · Dar de baja (diálogo)

Ficha del cliente   [Cobrar $ X] o [Nueva venta]   Más ▾: Editar · Subir documento · Asignar puntaje · Dar de baja
  solapas: Resumen · Créditos y pagos · Cobranza · Documentación · Datos
  ├─ Cobrar ─▶ panel «Cobrar» (caja · cuotas · medio · vista previa) ─▶ Pago registrado ─▶ recibo
  │                                            ├─ «Pagar otro importe» ─▶ Pagar cuota
  │                                            └─ cuota de un acuerdo ─▶ «Cobrar cuota del acuerdo» (su formulario)
  ├─ Créditos y pagos › número ─▶ Detalle de crédito
  ├─ Cobranza › Registrar contacto · promesa · acuerdo ─▶ panel lateral
  └─ Documentación › Ver ─▶ Detalle de documento

[Créditos] Cartera (Activos · Con cuotas vencidas, con Imprimir · Cancelados · Todos)
  ├─ número ─▶ Detalle de crédito   [Cobrar]   Más ▾: Adelantar · Imprimir plan · Cancelar
  ├─ cliente ─▶ Ficha del cliente
  └─ Cobrar ─▶ panel «Cobrar»

[Cobranza y mora] Clientes en mora (Todos · Crítica · Alta · Con promesa · Sin contactar · Más filtros) · Alertas
  ├─ fila: Cobrar ─▶ panel «Cobrar» · Más ▾: Registrar contacto · Registrar promesa · Ver crédito
  ├─ nombre ─▶ Ficha del cliente › Cobranza
  ├─ Más ▾ (bandeja): Ejecutar proceso ahora (confirma) · Registro de procesos
  └─ Alertas › fila ─▶ Ficha del cliente › Cobranza
Venta › aviso de mora ─▶ Ficha del cliente › Cobranza (sin permiso de mora: › Créditos y pagos)
Configuración de mora ─▶ sección Registro de procesos

[Documentación] Documentos (búsqueda · Pendientes · Vencidos · Rechazados · Verificados · Todos)
  ├─ Ver ─▶ Detalle de documento ─▶ «Ver ficha del cliente»
  ├─ ?clienteId= ─▶ modo «un cliente»: sus documentos, los faltantes para el crédito y «Volver a la venta»
  ├─ Más ▾: Descargar · Verificar (confirma) · Rechazar · Reemplazar ─▶ página de subida · Eliminar
  └─ Subir documento ─▶ diálogo único (con buscador de cliente)
Venta › Ir a documentación ─▶ página de subida (se conserva)

Se retiran, con aprobación (la dirección vieja redirige):
  • Cuotas vencidas, al filtro «Con cuotas vencidas» de la cartera;
  • Panel de mora, a la bandeja;
  • Ficha de mora, a la solapa Cobranza;
  • el botón Límites por puntaje de la ficha, que queda en el listado.
```

## 5. Oportunidades de simplificación (detalle)

Cada una conserva los POST, los `name` de los campos y las reglas. «Tanda» remite a §9.

| Id | Hoy | Propuesta | Dónde queda cada función | Componentes | Pasos (estimado) | Riesgo | Tanda |
|---|---|---|---|---|---|---|---|
| S-01 Cobrar en contexto | Pago múltiple dentro de la cartera desplegada (CRE-03) y Pagar cuota (CRE-10). Desde Clientes: 6 clics, 4 pantallas | Botón **«Cobrar»** en el encabezado de la ficha (si hay cuotas pendientes y permiso de cobrar), en el detalle del crédito y en cada fila de la bandeja. Abre un panel lateral con:<br>• arriba, el estado de la caja: «Caja abierta: …» o «No hay una caja abierta. Abrila para poder cobrar», con su enlace según el permiso;<br>• las cuotas del cliente, con lo vencido marcado primero;<br>• el medio de pago y la vista previa del servidor;<br>• el botón «Confirmar cobro de $ X».<br>Las cuotas de un acuerdo activo no se suman, porque el pago múltiple las rechaza (`CreditoService.cs:1764-1766`). Se muestran aparte, como «Cuota del acuerdo», con «Cobrar cuota del acuerdo», que usa su propio formulario y su POST (`Mora/RegistrarPagoAcuerdo`). Las cuotas con el historial de punitorio incompleto van a «Pagar cuota» hasta B-9 | El pago parcial y en dólares sigue en Pagar cuota, enlazado desde el panel («Pagar otro importe»). El adelanto, en «Más» del detalle | `.erp-dialogo` como panel lateral (patrón de la devolución de Ventas y del panel Producto), `PreviewPagoMultiple` y `RegistrarPagoMultiple` (`CreditoController.cs:1907, 1867`), con los datos de `Credito/PanelCliente` (CRE-04, que deja de estar sin consumidor y sale de la purga), `TheBury.formatCurrency`, `data-prevent-double-submit` | Buscar → nombre → Cobrar → Confirmar: 3 clics, 2 pantallas | Medio-alto: es dinero. Pide una lectura nueva, el estado de la caja del usuario (§5.1). La validación de los POST no cambia, salvo B-9 | 2 |
| S-02 La bandeja como lista de trabajo | Créditos › En mora, Cuotas vencidas, Panel y bandeja de Mora | La bandeja es la primera pestaña de Cobranza y mora:<br>• arriba, «En mora, pasados los 3 días de gracia: $ X entre N clientes · atraso promedio N días», con el monto en dólares al lado cuando lo hay;<br>• búsqueda a la vista y filtros rápidos con contador (Todos · Crítica · Alta · Con promesa · Sin contactar);<br>• los otros 10 filtros, en «Más filtros (n)», plegado;<br>• cada fila: cliente (enlace a la ficha), atraso, deuda, último contacto, «Cobrar» y «Más» | Indicadores del Panel:<br>• total, atraso promedio y dólares: en la línea de arriba;<br>• alertas activas: en el contador de la pestaña «Alertas»;<br>• contactos de hoy: un filtro rápido «Contactados hoy»;<br>• estado del proceso automático: en «Más» («Última revisión: …») y en el Registro de procesos;<br>• «Configuración»: en «Más».<br>«Ejecutar proceso», en «Más» de la bandeja. Cuotas vencidas y «En mora» de la cartera pasan al filtro «Con cuotas vencidas» de la cartera, con «Imprimir o guardar PDF» | `.erp-filtros-rapidos`, `<details>`, `.erp-menu[popover]`, `data-erp-cards`, `erp-listado.js` | 1 clic; filas a la vista a 1366 | Medio: cambian la navegación y las pruebas de Mora. Los contadores de los filtros son lecturas nuevas (§5.1). Depende de A-3 y A-4 | 4 |
| S-03 Una ficha por cliente | Ficha de mora aparte (MOR-09 a 18) | Solapa **«Cobranza»** de la ficha del cliente, visible con permiso de mora:<br>• deuda por crédito, con el número como enlace;<br>• contactos, promesas y acuerdos; cada acuerdo tiene «Activar», «Marcar incumplido» y «Cancelar» en su menú, cada uno con su diálogo;<br>• «Registrar contacto», «Registrar promesa» y «Crear acuerdo», en panel lateral.<br>`Mora/FichaCliente/{id}` redirige a la solapa: es un cambio de controller, que conserva los permisos | Todo el contenido de la ficha de mora, en la solapa. Sin permiso de mora, la solapa no aparece. El aviso de la venta apunta a la ficha del cliente para todos, lo que cambia `ValidacionVentaService.cs:415`, código de Ventas. La redirección no le sirve al Vendedor, porque el permiso lo frena antes | `data-tabs-teclado`, `.erp-datos`, `.erp-dialogo`, el mismo parcial y los mismos POST | Registrar un contacto desde la ficha: 2 clics, 2 campos | Alto: pasa de 4 a 5 solapas y cambian dos contratos. Depende de A-2 | 6 |
| S-04 Cartera plana | Agrupada por cliente, dos despliegues, sin enlace al detalle, sin paginar | Una fila por crédito:<br>• número (enlace al detalle);<br>• «Apellido, Nombre» con documento (enlace a la ficha);<br>• saldo, próxima cuota, cuotas vencidas y estado;<br>• «Cobrar» y «Más».<br>Búsqueda en vivo, filtros rápidos (Activos · Con cuotas vencidas · Cancelados · Todos) y paginación. El filtro de estado de hoy, con Finalizado y Generado, sigue en «Más filtros» | Pago de varias cuotas: en el panel «Cobrar». Banner rojo de deuda: contador del filtro. Cuotas vencidas e «Imprimir o guardar PDF»: el filtro «Con cuotas vencidas» | `erp-listado.js`, `erp-tabla-columnas.js`, `data-erp-cards`, `.erp-filtros-rapidos`, `.erp-menu[popover]` | Ver el detalle: 1 clic | Medio: cambian los selectores `data-credito-*` del pago múltiple; la paginación y los contadores son lecturas nuevas (§5.1) | 4 |
| S-05 Detalle con una acción | Tres botones de pago y 7 rojos; textos de desarrollo | Encabezado con número, cliente («Ver ficha del cliente»), saldo y próxima cuota, y **una acción principal: «Cobrar»**. «Más»: Adelantar cuota, Imprimir plan, Cancelar crédito (con su diálogo de motivo). En la tabla, «Pagar» por fila como enlace discreto y el punitorio de cada cuota desplegable. La aptitud en lugar de «Riesgo 6 pts» | Cancelar: último ítem de «Más», en rojo. Punitorio: sección desplegable de la cuota | El «Detalle con acción principal» de Ventas, promovido a `erp-detalle`; `.erp-menu[popover]`; `<details>` | Cobrar desde el detalle: 2 clics | Medio: 22 casos de contrato del detalle | 2 |
| S-06 Pagar cuota | 11 cajas antes del importe; la caja al final; aviso de error lejos del campo y vista previa vieja | Una franja arriba: cliente, crédito, cuota, «Debe hoy $ X» y la caja. Después, el importe y el medio, con la vista previa al lado. El desglose, plegado en «Detalle del cálculo». El error, junto al campo, y la vista previa se limpia (`limpiarPreview`). El botón dice «Confirmar pago de $ X». En el resultado: «Pago registrado», el recibo, «Volver a la ficha» y «Volver al crédito», también en Adelantar | Todo queda en la misma página | `.erp-encabezado`, `.erp-campo`, `.erp-total`, `<details>`, `TheBury.formatCurrency` | Los mismos clics; el importe a la vista a 1366 | Bajo: no cambian el formulario, los `name` ni los `data-pago-*` | 2 |
| S-07 Listado de clientes | 3,5 filas por pantalla, menú recortado, «Riesgo» igual para todos, tarjetas duplicadas | Un primario, «Nuevo cliente»; «Importar / Exportar» y Calidad de datos como hoy. Búsqueda en vivo por nombre, documento o teléfono. Filtros rápidos (Activos · Inactivos · Documentación pendiente · Todos) y «Más filtros». Fila en dos líneas: «Apellido, Nombre» a 16 px y, debajo, documento y teléfono, con las insignias de hoy («Posible duplicado», «Área pendiente», «Requiere configuración»). Aptitud en una pastilla. «Más» con Editar, Ver créditos, Subir documento y Dar de baja. Columnas configurables. A 390, la misma tabla como tarjetas | Límites por puntaje: «Más» del encabezado (A-6). «Riesgo»: se retira (A-5). Barra de marcados: igual | `erp-listado.js`, `erp-tabla-columnas.js`, `data-erp-cards`, `.erp-filtros-rapidos`, `.erp-menu[popover]` con `TheBury.anclarPopover` | Encontrar y abrir: igual; unas 7 filas por pantalla | Medio: se conservan los títulos y `cliente-list-title` que fijan las pruebas. El filtro «Documentación pendiente» y los contadores son lecturas nuevas (§5.1) | 3a |
| S-08 Gestión de mora en un panel | Tres `<details>` en la columna derecha; el error borra lo escrito | Panel lateral a ancho completo desde la fila de la bandeja y desde la solapa Cobranza:<br>• la alerta activa viene elegida;<br>• el resultado del contacto se elige con botones grandes;<br>• el teléfono es un enlace para llamar;<br>• si el servidor rechaza, el panel vuelve a abrirse con lo escrito | Los mismos tres formularios y sus campos. Para no perder lo escrito, los POST responden al panel (JSON) en lugar de redirigir, con la misma validación (§5.1) | `.erp-dialogo`, `.erp-campo`, `TheBury.formularioModal` | 2 clics, 2 campos | Medio: se conservan los 12 `name`, pero cambia la respuesta de tres POST | 4 |
| S-09 Formulario único | Alta en 5 pasos, edición en pestañas, drawer y página para cada una | Un solo parcial con los 38 campos de hoy:<br>• lo esencial arriba: nombre, apellido, documento, teléfono con área, domicilio y localidad;<br>• en secciones desplegables: Cónyuge, Laboral e ingresos y Crédito, con los 5 campos del crédito personalizado;<br>• se conserva la variante por permiso: «Observaciones y estado» o la configuración crediticia;<br>• los campos ocultos siguen viajando (`Id`, `RowVersion`, `NombreCompleto`, `PuntajeRiesgo`, `NivelRiesgo` y otros);<br>• obligatorios marcados y errores asociados al campo | **El drawer:** desde el listado y desde «Editar» de la ficha, que al guardar vuelve a la ficha.<br>**`Edit_tw` se conserva** para todas las entradas con `returnUrl` (el contrato, la configuración de la venta, el aviso de actualización y Calidad de datos), con su aviso de Calidad de datos.<br>**`Create_tw`** redirige al listado con el drawer abierto. El alta desde el Inicio termina en la ficha del cliente nuevo, como hoy | `.erp-campo`, `<details>`, `localidad-buscador.js`, `_TipoDocumentoOpciones` y `_ProvinciaOpciones` sin cambios | Alta: 2 clics, lo esencial en una vista | Alto: cinco pruebas fijan los pasos y los ids. CUIL, teléfonos y localidades no cambian de regla. El permiso de los GET del drawer es B-4 | 3b |
| S-10 Ficha del cliente | Aptitud ×3, BCRA ×2, cinco conceptos de riesgo, sin cobro, sin lo laboral | Encabezado: «Apellido, Nombre», documento, teléfono (enlace para llamar), estado y una franja: «Puede sacar crédito hasta $ X» o «No puede sacar crédito: tiene una cuota con más de 30 días de atraso», con los motivos plegados. Una acción principal según el estado. «Más»: Editar, Subir documento, Asignar puntaje, Dar de baja. Solapas: Resumen · Créditos y pagos · Cobranza (S-03) · Documentación · Datos. BCRA y documentación una sola vez. Lo laboral, los ingresos y el cónyuge, en Datos, solo con el permiso que se defina en B-4 y B-15; sin él no se muestran (hoy el nombre del cónyuge se ve con permiso de consulta) | Todo lo de hoy, una sola vez. `#referencias-card` abre la solapa Datos | `.erp-encabezado`, `.erp-datos`, `.erp-seccion`, `data-tabs-teclado`, `.erp-menu[popover]` | Saber si puede comprar a crédito: un dato a la vista | Medio: varios contratos de la ficha. El cálculo de la aptitud no cambia | 3a |
| S-11 Opciones avanzadas | Registro de procesos como pestaña; «Ejecutar proceso» sin confirmar | Registro de procesos como sección de Configuración de mora. «Ejecutar proceso ahora» en «Más» de la bandeja, con `confirmAction`: «Revisar las cuotas vencidas ahora», la consecuencia y el botón con el verbo | `/Mora/Logs` se conserva como dirección | `confirmAction` | — | Bajo | 4 |
| S-12 Límites por puntaje | Diálogo en el listado y en la ficha, con 6 campos sin etiqueta y sin manejo del foco; en solo lectura para quien no puede cambiarlo | Un solo lugar: «Más» del encabezado del listado, con `.erp-dialogo`, etiquetas y el permiso de hoy (A-6). En solo lectura para quien no puede cambiarlo, como hoy | Se quita el botón de la ficha. Configuración › Crédito personal sigue igual. «Asignar puntaje manual» sigue en la ficha, en «Más» | `.erp-dialogo` | — | Bajo | 3a |
| S-13 Documentos | Agrupado por cliente, un desplegable de 247, 6 íconos por fila | Un documento por fila: cliente «Apellido, Nombre» (enlace a la ficha › Documentación), tipo, estado y vencimiento. Búsqueda en vivo, con un filtro de texto nuevo (§5.1). Filtros rápidos (Pendientes de verificar, por defecto · Vencidos · Rechazados · Verificados · Todos). «Ver» y «Más»: Descargar, Verificar (con confirmación), Rechazar, Reemplazar, Eliminar | **Los documentos de un cliente:** su ficha, la búsqueda y el modo «un cliente» (`?clienteId=`).<br>**El modo «un cliente» se conserva** con el panel de faltantes para el crédito, «Volver a la venta» y la vuelta a la configuración del crédito después de subir. Es el circuito de la venta a crédito (`VentaController.cs:858-864`).<br>**Los contadores:** en los filtros | `erp-listado.js`, `data-erp-cards` en lugar del motor propio, `.erp-filtros-rapidos`, `.erp-menu[popover]` | Revisar lo pendiente: 1 clic | Medio: cambian ids de diálogos fijados por pruebas; el circuito de la venta se prueba entero | 5 |
| S-14 Un diálogo de subida y uno de rechazo | 4 interfaces para subir y 3 para rechazar | Un parcial de subida para el listado y la ficha, y uno de rechazo para el listado, la ficha y el detalle. Desde la ficha, el cliente viene elegido; desde el listado, con buscador | **La página de subida se conserva**, con la escala legible. La usan «Ir a documentación» del asistente de la venta (`venta-create.js:3155`) y «Reemplazar» del detalle.<br>**El diálogo de la venta se conserva:** vive en el asistente y envía al mismo POST | `.erp-dialogo`, `documento-module.js`, `TheBury.confirmActionWithNote` | Subir desde el listado: sin cambiar de pantalla | Medio | 5 |
| S-15 Baja en un diálogo | Página que avisa el bloqueo al final, con números que se contradicen | Diálogo desde «Más». Si no se puede: «No se puede dar de baja: tiene 1 crédito activo» y «Ver créditos». Si se puede: la consecuencia («No se puede deshacer») y «Dar de baja», en tono de peligro (STANDARD §8 bis) | La página queda de respaldo sin enlaces | `.erp-dialogo` | Igual, con el motivo a la vista | Bajo | 3a |
| S-16 Textos | Seis nombres para el riesgo, cuatro para la ficha, valores internos, jerga | Reemplazos de la tabla de §7.1. Los que nombran una regla se escriben desde el código de la regla | — | Helpers `*Ui.cs` de textos de estados, como ya hace Mora | — | Bajo | 1 |
| S-17 Guía de ayuda | Explicaciones fijas en pantalla; Clientes sin guía | Una guía por tarea (cargar un cliente, cobrar, gestionar la mora, revisar la documentación), con «¿Cómo funciona?» en el encabezado de cada pestaña | Las explicaciones fijas pasan a la guía | `_DialogoGuias` | — | Bajo | 6, después de la aceptación |

### 5.1 Lecturas nuevas y cambios de contrato que pide el rediseño

Ninguno cambia una regla. Todos se declaran en su tanda y van con su prueba.

| Qué | Para qué | Tipo | Tanda |
|---|---|---|---|
| Estado de la caja del usuario | Mostrarlo al abrir el cobro (S-01, S-06) | Lectura nueva | 2 |
| Datos del panel «Cobrar» | Las cuotas del cliente con su `RowVersion`. Se reutiliza `Credito/PanelCliente`, que sale de la purga | Lectura existente, con consumidor nuevo | 2 |
| Freno del historial de punitorio en el pago múltiple | Igualar la garantía del pago individual (B-9) | Cambio funcional aprobado aparte | Antes de la 2 |
| Nombre «Apellido, Nombre» en los mapas de crédito y documento | Corregir el nombre de pila (B-16) | Mapeo | 1 |
| Destino del aviso de mora de la venta | Que lleve a la ficha del cliente, que el Vendedor puede ver (`ValidacionVentaService.cs:415`, de Ventas) | Texto de una URL | 1 |
| Filtro «Documentación pendiente» y contadores del listado de clientes | S-07 | Lectura nueva | 3a |
| Filtro «Con cuotas vencidas» y aptitud por fila del listado de clientes | S-07, B-14 | Lectura nueva | 3a |
| Paginación y contadores de la cartera | S-04 | Lectura nueva | 4 |
| Contadores de la bandeja y filtro «Contactados hoy» | S-02 | Lectura nueva | 4 |
| Respuesta de los POST de contacto, promesa y acuerdo | Que el panel no pierda lo escrito (S-08). Misma validación, respuesta JSON | Contrato de la respuesta | 4 |
| Redirecciones: Panel de mora a la bandeja, Cuotas vencidas a la cartera filtrada | S-02 | Controller | 4 |
| Búsqueda de texto en Documentación | S-13 (`DocumentoClienteFilterViewModel` no la tiene) | Lectura nueva | 5 |
| Redirección de la ficha de mora a la solapa Cobranza | S-03 | Controller | 6 |

## 6. Matriz de decisiones (§27.3)

| Pantalla o componente | Decisión | Justificación |
|---|---|---|
| Listado de clientes (CLI-01) | RECONSTRUIR | Sobre `erp-listado` y la escala del ERP: de 3,5 a unas 7 filas por pantalla |
| Filtros del listado (CLI-02) | REORGANIZAR | Filtros rápidos con contador y «Más filtros»; sin «Riesgo» (A-5) |
| Tabla y tarjetas (CLI-03) | REEMPLAZAR | Una tabla con `data-erp-cards` en lugar de dos marcados |
| Menú de fila (CLI-04) | REEMPLAZAR | `.erp-menu[popover]` anclado; hoy queda recortado |
| Marcados (CLI-05) | CONSERVAR | Funciona; solo la escala y la consecuencia en las confirmaciones |
| Drawer de alta (CLI-06) | RECONSTRUIR | Formulario único con lo esencial arriba (S-09) |
| Drawer de edición (CLI-07) | FUSIONAR | El mismo parcial que el alta |
| Página Nuevo cliente (CLI-08) | ELIMINAR CON APROBACIÓN | Solo la usa el Inicio; redirige al drawer |
| Página Editar (CLI-09) | MEJORAR | Se conserva para todas las entradas con `returnUrl` (contrato, venta, aviso de actualización, Calidad de datos), con el parcial único |
| Página Dar de baja (CLI-10) | REEMPLAZAR | Diálogo que dice primero si se puede (S-15); la página queda de respaldo |
| Encabezado de la ficha (CLI-11) | RECONSTRUIR | Una franja de aptitud y una acción principal según el estado |
| Resumen (CLI-12) | REORGANIZAR | Cada dato una vez |
| Garante (CLI-13) | MEJORAR | `.erp-dialogo` y resultados operables con teclado |
| BCRA (CLI-14) | MEJORAR | Una sola vez |
| Solapa Crédito (CLI-15) | REORGANIZAR | «Créditos y pagos»: créditos con enlace, cupo y puntaje sin jerga |
| Puntaje manual (CLI-16) | MEJORAR | `.erp-dialogo`, tildes, en «Más» |
| Límites por puntaje (CLI-17) | REUBICAR | Un solo lugar, el «Más» del listado, con el diálogo arreglado; se quita el botón de la ficha (S-12, A-6) |
| Solapa Documentación (CLI-18) | MEJORAR | Acciones con texto; «Ver» abre el detalle |
| Diálogos de documento de la ficha (CLI-19) | FUSIONAR | Diálogos únicos de subida y rechazo (S-14) |
| Solapa Datos (CLI-20) | MEJORAR | Suma lo laboral y los ingresos, con permiso (B-4, B-15); la baja pasa a «Más» |
| Referencias (CLI-21) | MEJORAR | Texto correcto, sin el párrafo fijo; `#referencias-card` abre la solapa |
| «Actualizar datos» y «Completar datos del cliente» (CLI-22, 23) | CONSERVAR | Canónicos y compartidos con la venta |
| Importar / Exportar y Calidad de datos (CLI-29, 30) | CONSERVAR | Decisiones #441 y #459 |
| Buscador de localidad (CLI-31) | CONSERVAR | Regla de localidades oficiales |
| Acciones sin interfaz (CLI-27, 28; DOC-17 a 19) | ELIMINAR CON APROBACIÓN | En la purga, salvo que quieras su interfaz (B-10) |
| Cartera (CRE-01) | RECONSTRUIR | Una fila por crédito, con enlace al detalle (S-04) |
| Pestaña En mora (CRE-02) | FUSIONAR | Filtro «Con cuotas vencidas» de la cartera |
| Panel del cliente y pago múltiple (CRE-03, 04) | REUBICAR | Contenido del panel «Cobrar» (S-01), con los mismos endpoints; `PanelCliente` alimenta el panel y sale de la purga |
| Detalle de crédito (CRE-05) | REORGANIZAR | Una acción principal (S-05) |
| Aprobar y Rechazar (CRE-06, 07) | ELIMINAR CON APROBACIÓN | El estado «Solicitado» no se produce |
| Cancelar crédito (CRE-08) | REUBICAR | Ítem peligroso de «Más», con su diálogo |
| Punitorio por cuota (CRE-09) | MEJORAR | Sección desplegable de la cuota |
| Pagar cuota y resultado (CRE-10, 11) | MEJORAR | Importe primero, caja a la vista, error junto al campo, botón con el importe (S-06) |
| Adelantar cuota (CRE-12) | MEJORAR | El mismo orden que Pagar cuota y salida al crédito |
| Cuotas vencidas (CRE-13) | ELIMINAR CON APROBACIÓN | Repite el filtro «Con cuotas vencidas» de la cartera; redirige a él, que conserva «Imprimir o guardar PDF» |
| Configurar el crédito de la venta (CRE-14) | MEJORAR | Solo escala y textos (A-11) |
| Configurador embebido, contrato, dólares, recibo (CRE-15 a 23, 25 a 27) | CONSERVAR | Fuera de alcance; dólares sin validar |
| Acciones retiradas que redirigen (CRE-24) | ELIMINAR CON APROBACIÓN | En la purga; hoy solo redirigen |
| Cobro de acuerdo (CRE-28, MOR-15) | MEJORAR | Formulario propio, «Cobrar cuota del acuerdo», desde el panel «Cobrar» y la solapa Cobranza, con su POST de hoy: el pago múltiple no cobra acuerdos. El permiso del Cajero es B-2 |
| Panel de mora (MOR-01 a 04) | FUSIONAR | En la bandeja: total, atraso promedio y dólares arriba; alertas activas en su pestaña; contactos de hoy como filtro; estado del proceso y Configuración en «Más» |
| Ejecutar proceso (MOR-05) | REUBICAR | «Más» de la bandeja, con confirmación |
| Bandeja (MOR-06 a 08) | REORGANIZAR | La lista única de «quién debe» (S-02) |
| Ficha de mora (MOR-09 a 14) | FUSIONAR | Solapa Cobranza de la ficha del cliente (S-03) |
| Contacto, promesa y acuerdo (MOR-16 a 18) | REEMPLAZAR | Panel lateral que no pierde lo escrito (S-08) |
| Alertas (MOR-19, 20) | MEJORAR | Paginada y con enlace a la ficha |
| Registro de procesos (MOR-21) | REUBICAR | Sección de Configuración de mora (S-11) |
| Aviso de mora en la venta (MOR-22) | MEJORAR | Lleva a la ficha del cliente, que el Vendedor sí puede ver |
| Configuración de mora (MOR-23) | CONSERVAR | Ya usa la escala del ERP; suma la sección del registro |
| Listado agrupado de documentos (DOC-01, 04) | RECONSTRUIR | Listado plano con búsqueda (S-13) |
| Listado de un cliente (DOC-02) | CONSERVAR | Modo «un cliente» del listado (`?clienteId=`), con los faltantes del crédito y «Volver a la venta» |
| Filtros y paginación (DOC-03, 06) | REORGANIZAR | Filtros rápidos con contador |
| Fila de documento (DOC-05) | MEJORAR | «Ver» con texto y «Más» |
| Subir y rechazar (DOC-07, 08) | FUSIONAR | Un parcial de cada uno para todo el módulo |
| Detalle de documento (DOC-09 a 11) | MEJORAR | Acción principal según el estado; rechazo en diálogo |
| Página de subida (DOC-12) | MEJORAR | Se conserva, con la escala legible: la usan el asistente de la venta y «Reemplazar» |
| Documentación de la venta (DOC-14, 16) | CONSERVAR | DOC-14 vive en Documentación (modo «un cliente») y DOC-16 en el asistente de Ventas; los dos se conservan |
| Barra de pestañas del módulo | CONSERVAR | `NavegacionModulos`; Cobranza y mora pasa de 4 a 2 subpestañas |

## 7. Recomendaciones por problema (§27.6)

Una recomendación por problema del diagnóstico.

| Problema | Recomendación | Dónde |
|---|---|---|
| P-01 La ficha no cobra | Botón «Cobrar» en el encabezado de la ficha y en la de mora, que abre el panel «Cobrar» | S-01, S-10 |
| P-02 La caja cerrada se descubre al final | Mostrar el estado de la caja al abrir el cobro y deshabilitar «Confirmar» con el motivo escrito; el permiso del Gerente es B-1 | S-01, S-06, B-1 |
| P-03 La cartera no lleva al detalle | El número del crédito como enlace al detalle | S-04 (y en la tanda 1, como enlace en la cartera actual) |
| P-04 Cinco caminos para cobrar | Un solo «Cobrar» por pantalla; el resto, en «Más» o como enlace discreto | S-01, S-05 |
| P-05 Vista previa vieja con un importe mayor | Error junto al campo, `aria-invalid="true"` y la vista previa limpia | S-06 |
| P-06 Dos cifras de «quién debe» | Las dos definiciones con su nombre (A-4), el importe refrescado al pagar (B-17) y «Con acuerdo» con B-18 | S-02, A-4, B-17, B-18 |
| P-07 Seis maneras de nombrar el riesgo | Una franja de aptitud; retirar «Riesgo»; «Puntaje» solo en Créditos y pagos | S-10, A-5, S-16 |
| P-08 Nombre de pila | Corregir el mapeo con una prueba | B-16, tanda 1 |
| P-09 Cuatro nombres para la ficha y dos fichas | «Ver ficha del cliente» y «Volver a la ficha» en todo el módulo; una sola ficha | S-16, S-03 |
| P-10 La ficha repite y omite | Cada dato una vez; lo laboral y los ingresos en Datos, con permiso | S-10, B-4 |
| P-11 Letra chica | `erp-legible` en la raíz de cada pantalla y las clases locales migradas a `btn-erp-*`, `input-erp` y `.erp-campo` | Todas las tandas, desde la 2 |
| P-12 Controles chicos | `--erp-control` (40 px), 44 px con puntero grueso, acciones con texto | Con la escala |
| P-13 Contraste y mayúsculas | Un par de colores de peligro que llegue a 7:1, en `palette.css` (coordinador); la falla AA del chip, primero; sin `text-transform: uppercase` | Tanda 0 y la tanda de cada pantalla |
| P-14 Sin componentes canónicos | Migrar a los canónicos al rediseñar cada pantalla, sin CSS nuevo propio | Todas |
| P-15 Bandeja sin filas a la vista | Búsqueda y filtros rápidos a la vista; el resto, plegado; Alertas paginada | S-02 |
| P-16 Listado con pocas filas | Fila en dos líneas con la escala del ERP, anchos en `rem`, sin recortes | S-07 |
| P-17 Pagar cuota: el importe lejos | Importe primero, desglose plegado, importe en el botón | S-06 |
| P-18 Cartera agrupada sin paginar | Tabla plana paginada | S-04 |
| P-19 Documentación agrupada | Listado plano con búsqueda | S-13 |
| P-20 Baja: el motivo abajo | Diálogo con el bloqueo primero y los números corregidos | S-15 |
| P-21 Valores internos | Helpers de textos de estados para crédito, documento y prioridad; los porcentajes con coma | S-16, tanda 0 |
| P-22 Textos de desarrollo | Quitarlos o reemplazarlos (§7.1) | S-16 |
| P-23 Explicaciones fijas | Pasarlas a «¿Cómo funciona?» | S-17 |
| P-24 Textos equivocados | Corregirlos desde el código de cada regla; formatos de archivo con B-12 | S-16, B-12 |
| P-25 Avisos que se pierden | Dibujar `Warning` e `Info` en la ficha y conservar el `Info` de la cartera | Tanda 1 |
| P-26 Menú de fila tapado | `.erp-menu[popover]` anclado, que devuelve el foco | S-07 (en la tanda 1, ya en el listado actual) |
| P-27 Acciones sin confirmar | `confirmAction` en Ejecutar proceso, Marcar incumplida y Verificar; «Reemplazar» nunca como principal | Tanda 1 |
| P-28 Permisos que la pantalla no respeta | Ocultar lo que no se puede usar; el aviso de mora de la venta, a la ficha del cliente (cambia `ValidacionVentaService.cs:415`, de Ventas); sueldo y cónyuge con B-4 | Tanda 1, B-2, B-4 |
| P-29 Vocabulario de la baja | Las dos acciones con su consecuencia en la confirmación; desactivar con B-11 | S-15, B-11 |
| P-30 Tarjeta del acuerdo con tres formularios | El pago, con «Cobrar cuota del acuerdo» (su formulario y su POST); activar, incumplir y cancelar, en «Más», cada uno con su diálogo | S-01, S-03, S-08 |
| P-31 Mora pierde lo escrito | Los POST responden al panel, y el panel conserva lo escrito cuando el servidor rechaza | S-08, §5.1 |
| P-32 Acuerdo a ciegas | Vista previa de solo lectura y límites a la vista | B-7 |
| P-33 Contacto manual | Alerta elegida, resultado con botones, teléfono como enlace para llamar | S-08 |
| P-34 Dos modelos de formulario | Formulario único | S-09 |
| P-35 Errores sin asociar | El patrón de `.erp-campo`: mensaje junto al campo, `aria-describedby`, `aria-invalid`, obligatorios marcados | S-09 y cada formulario |
| P-36 Límites por puntaje | Un solo lugar, con `.erp-dialogo`, etiquetas y foco | S-12, A-6 |
| P-37 Importe sobre el tope sin aviso | Avisar junto al campo | B-19 (coordinador) |
| P-38 Alertas sin camino a la ficha | Cada alerta enlaza a la ficha › Cobranza; el texto se arma con los datos de hoy | Tanda 1 (enlace), S-02 |
| P-39 `#referencias-card` | Que abra la solapa Datos | Tanda 1 |
| P-40 Cuotas vencidas sin entrada | Retirarla con redirección al filtro «Con cuotas vencidas» de la cartera, que conserva la impresión | S-04 |
| P-41 Adelanto sin salida | «Volver al crédito» y documentos en el resultado; «Ver documento» abre el detalle | Tanda 1 |
| P-42 El flujo cambia de módulo en el menú | Marcar «Ventas» mientras se configura el crédito de una venta | Tanda 2, con A-11 |
| P-43 Configuración con la letra más chica | Escala legible y el resumen sin 3,3 pantallas de alto | A-11, tanda 2 |
| P-44 Un centavo de diferencia en el resumen | Confirmarlo y mostrar la cuota real | B-20 |
| P-45 Cuotas como texto libre | Lista de las cantidades que valen | A-11, tanda 2 |
| P-46 Garante sin teclado | Un botón por resultado y `role="status"` | Tanda 3a |
| P-47 Tres indicadores de foco | Una regla única de `:focus-visible` con `outline` real | Tanda 0 (coordinador) |
| P-48 Deuda técnica | Se reduce al migrar cada pantalla; lo muerto, en la purga | Todas, purga |

### 7.1 Textos: una sola forma de decir cada cosa

| Hoy | Propuesto |
|---|---|
| «Ver cliente», «Ver legajo del cliente», «Ver perfil del cliente», «Volver al Cliente» | «Ver ficha del cliente» |
| «Volver al legajo» | «Volver a la ficha» |
| «AprobadoCondicional», «PendienteConfiguracion», «Critica» | «Aprobado con condiciones», «Falta configurar», «Crítica» |
| «Formato image/jpeg» | «Imagen JPG» |
| «Éste es el resultado persistido de la operación» | «Pago registrado» |
| «Previsualización calculada por el servidor», «se recalculan en el servidor al confirmar», «El backend valida los importes finales», «Las acciones de pago existentes conservan su comportamiento», «Datos preservados… en campos ocultos» | Se quitan |
| «Supera el umbral de NoApto de 30 días» | «Tiene una cuota con más de 30 días de atraso» (verificar el texto exacto de la regla) |
| «Identificadores Pago #13 · Caja #2» | «Pago n.º 13 · Caja n.º 2» |
| «Estado del cálculo: Calculado», «(automática)» | Se quitan |
| «1 pendientes», «cuota(s) vencida(s)» | Singular y plural reales |
| «Subir Documento», «Reemplazar Documento» | «Subir documento», «Reemplazar documento» |
| «calculo automatico», «Describi por que», «LIMITE ACTUAL» | Con tildes y sin mayúsculas sostenidas |
| «Ver detalle por cuota» sobre el importe | «Cuota de» |
| «Confirmar acción · ¿Está seguro…? · Confirmar» al eliminar un documento | Título con la acción, la consecuencia y el verbo (STANDARD §8 bis) |
| «Desactivar» y «Dar de baja» sin explicación | Las dos con su consecuencia en la confirmación |

## 8. Propuesta visual: wireframes (§27.5)

Bocetos a 1366×768, con la escala vigente del ERP (A-1): 16 px en texto y botones, 15 en celdas, nunca menos de 13. `[Botón]` es el primario, `(botón)` un secundario y `Más ▾` un `.erp-menu[popover]`.

### 8.1 Listado de clientes

Hoy: encabezado de dos filas, cinco botones del mismo peso, filtros que recargan, la primera fila en y≈442 y 3,5 filas a la vista.

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ Clientes · Créditos · Cobranza y mora · Documentación                    (¿Cómo funciona?) │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ [🔍 Buscar por nombre, documento o teléfono ......]  (Importar / Exportar) (Calidad) [+ Nuevo cliente] │
│ ( Activos 241 ) ( Inactivos 12 ) ( Documentación pendiente 18 ) ( Todos 253 )  (Más filtros ▾) │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ ☐ │ Cliente                          │ Teléfono       │ Crédito             │              │
│ ☐ │ Apellido, Nombre                 │ (área) número  │ ● Puede sacar       │ (Ver) Más ▾  │
│   │ DNI ··· · Localidad              │                │   hasta $ ···       │              │
│ ☐ │ Apellido, Nombre                 │ (área) número  │ ● Tiene deuda       │ (Ver) Más ▾  │
│   │ DNI ··· · Localidad              │                │   vencida           │              │
│   …  (unas 7 filas a la vista)                                                            │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Mostrando 1-25 de 241                      ‹ Anterior   1  2  3 …  Siguiente ›            │
└──────────────────────────────────────────────────────────────────────────────────────────┘
Más ▾: Editar · Ver créditos · Subir documento · ─── · Dar de baja (rojo)
Más ▾ del encabezado, junto a «Importar / Exportar»: Límites por puntaje.
Debajo del documento, las insignias de hoy cuando corresponden: «Posible duplicado», «Área pendiente», «Requiere configuración».
Con marcas: la barra de hoy (Exportar · Desactivar · Quitar marcas · Dar de baja).
A 390: la misma tabla como tarjetas, con el nombre arriba a 16 px y «Ver» y «Más» en la misma línea.
```

### 8.2 Ficha del cliente con deuda vencida

Hoy: cuatro indicadores, el banner de aptitud y sus motivos repetidos, BCRA y documentación dos veces, «Mora: 50 días» sin acción y ningún «Cobrar».

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a clientes                                                                      │
│ Apellido, Nombre                                                  [Cobrar $ 12.000]  Más ▾ │
│ DNI ··· · (área) número · Localidad · Activo                                             │
│ ┌──────────────────────────────────────────────────────────────────────────────────────┐ │
│ │ ! No puede sacar crédito: tiene una cuota con más de 30 días de atraso. (Ver motivos ▾)│ │
│ └──────────────────────────────────────────────────────────────────────────────────────┘ │
│  Debe vencido $ 12.000 │ Saldo total $ 48.000 │ Próxima cuota 10/01 │ Documentación: completa │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Resumen · Créditos y pagos · Cobranza (2) · Documentación · Datos                        │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Créditos activos                                                                         │
│  CRE-… (enlace) · 12 cuotas · saldo $ 48.000 · 2 vencidas (50 días)          (Cobrar)    │
│ Últimos pagos                                                                            │
│  05/12 · $ 6.000 · Caja n.º 2                                                (Recibo)    │
│ BCRA: situación 1 (consultado el …)                                                      │
└──────────────────────────────────────────────────────────────────────────────────────────┘
Sin deuda, la acción principal es [Nueva venta] (B-13).
```

### 8.3 Panel «Cobrar»

Hoy: el pago de varias cuotas está dentro de la cartera desplegada, «Pagar cuota» tiene 11 cajas antes del importe y la caja se descubre al final.

```
                               ┌────────────────────────────────────────────────────────┐
                               │ Cobrar a Apellido, Nombre                          ✕   │
                               │ ● Caja abierta: Caja n.º 2 (desde las 9:00)            │
                               │   (si no hay: «No hay una caja abierta. Abrila para    │
                               │    poder cobrar», (Ir a Caja) y el botón deshabilitado │
                               │    con ese motivo a la vista)                          │
                               ├────────────────────────────────────────────────────────┤
                               │ ☑ CRE-… cuota 3 · venció 05/11 · 50 días    $ 6.000    │
                               │ ☑ CRE-… cuota 4 · venció 05/12 · 20 días    $ 6.000    │
                               │ ☐ CRE-… cuota 5 · vence 05/01               $ 6.000    │
                               │   (Ver lo que suma cada cuota ▾)                       │
                               ├────────────────────────────────────────────────────────┤
                               │ Medio de pago   ( Efectivo ▾ )                         │
                               │ Total a cobrar                        $ 12.000         │
                               │ (Pagar otro importe ›)                                 │
                               ├────────────────────────────────────────────────────────┤
                               │ (Cancelar)                [Confirmar cobro de $ 12.000] │
                               └────────────────────────────────────────────────────────┘
Después: «Pago registrado» · (Imprimir recibo) · (Volver a la ficha).
El total sale de la vista previa del servidor, como hoy.
Las cuotas de un acuerdo activo aparecen aparte, como «Cuota del acuerdo», con (Cobrar cuota del acuerdo), que abre su propio formulario.
Las cuotas con el historial de punitorio incompleto llevan a «Pagar cuota» hasta B-9.
```

### 8.4 Cartera de créditos y detalle

Hoy: banner rojo, clientes agrupados por nombre de pila, el primer cliente en y≈550, el número sin enlace; en el detalle, tres botones para pagar y 7 rojos.

```
Cartera
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ [🔍 Cliente, documento o número de crédito ........]                       (Más filtros ▾) │
│ ( Activos 48 ) ( Con cuotas vencidas 36 ) ( Cancelados 9 ) ( Todos 61 )                  │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Crédito  │ Cliente                 │ Saldo     │ Próxima cuota │ Vencidas    │             │
│ CRE-… ›  │ Apellido, Nombre · DNI  │ $ 48.000  │ 05/01 $ 6.000 │ 2 (50 días) │ (Cobrar) Más ▾ │
│ CRE-… ›  │ Apellido, Nombre · DNI  │ $ 30.000  │ 10/01 $ 5.000 │ —           │ (Cobrar) Más ▾ │
└──────────────────────────────────────────────────────────────────────────────────────────┘

Detalle de crédito
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ ‹ Volver a la cartera                                                                    │
│ Crédito CRE-… · Apellido, Nombre (Ver ficha del cliente)        [Cobrar $ 12.000]  Más ▾ │
│ Saldo $ 48.000 · 12 cuotas de $ 6.000 · 2 vencidas · Venta n.º … (Ver venta)             │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Plan de cuotas                                                                           │
│  N.º │ Vence │ Importe │ Pagado │ Estado           │                                     │
│  3   │ 05/11 │ $ 6.000 │ —      │ Vencida, 50 días │ (Pagar)  (Punitorio ▾)              │
│  4   │ 05/12 │ $ 6.000 │ —      │ Vencida, 20 días │ (Pagar)                             │
│  5   │ 05/01 │ $ 6.000 │ —      │ Pendiente        │                                     │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ ▸ Cliente y garante   ▸ Contrato y documentos   ▸ Cupo                                   │
└──────────────────────────────────────────────────────────────────────────────────────────┘
Más ▾: Adelantar cuota · Imprimir plan · ─── · Cancelar crédito (rojo, con motivo)
Con el filtro «Con cuotas vencidas»: (Imprimir o guardar PDF), como hoy en Cuotas vencidas.
```

### 8.5 Bandeja de cobranza

Hoy: 12 filtros abiertos llenan la pantalla, solo «Ver ficha» por fila, y el Panel muestra indicadores sin enlace.

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ Clientes en mora · Alertas (14)                                (¿Cómo funciona?)  Más ▾  │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ En mora, pasados los 3 días de gracia: $ 120.000 entre 27 clientes · atraso promedio N días │
│ [🔍 Nombre o documento ..........]                                      (Más filtros ▾)   │
│ ( Todos 27 ) ( Crítica 12 ) ( Con promesa 1 ) ( Sin contactar 25 ) ( Contactados hoy 0 )   │
│ (Ver todas las cuotas vencidas, también en gracia, en Créditos ›)                         │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Cliente                │ Atraso    │ Deuda     │ Último contacto        │                  │
│ Apellido, Nombre ›     │ 50 días   │ $ 12.000  │ Sin contactar          │ (Cobrar) Más ▾   │
│ (área) número          │ ● Crítica │           │                        │                  │
│ Apellido, Nombre ›     │ 20 días   │ $ 6.000   │ 12/12 · prometió 20/12 │ (Cobrar) Más ▾   │
└──────────────────────────────────────────────────────────────────────────────────────────┘
Fila › Más ▾: Registrar contacto · Registrar promesa · Ver crédito
Bandeja › Más ▾: Última revisión: hoy 6:00 · Ejecutar proceso ahora (confirma) · Registro de procesos · Configuración
Registrar contacto: panel lateral a ancho completo; la alerta viene elegida; el resultado con botones grandes.
```

### 8.6 Documentación

Hoy: un desplegable de 247 clientes, 9 columnas de contadores y 6 íconos sin texto por documento.

```
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ Documentos                                                              [+ Subir documento] │
│ [🔍 Cliente o documento ..........]                                     (Más filtros ▾)   │
│ ( Pendientes de verificar 18 ) ( Vencidos 4 ) ( Rechazados 2 ) ( Verificados 190 ) ( Todos ) │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ Cliente              │ Documento          │ Estado        │ Vence  │                     │
│ Apellido, Nombre ›   │ Recibo de sueldo   │ ● Pendiente   │ —      │ (Ver) Más ▾         │
│ Apellido, Nombre ›   │ DNI (frente)       │ ● Vencido     │ 01/12  │ (Ver) Más ▾         │
└──────────────────────────────────────────────────────────────────────────────────────────┘
Más ▾: Descargar · Verificar (confirma) · Rechazar (motivo) · Reemplazar · ─── · Eliminar (rojo)
Subir documento: el diálogo único, con buscador de cliente (desde la ficha, el cliente viene elegido).
Con ?clienteId= (desde la venta a crédito o la ficha): los documentos de ese cliente, el panel «Documentación obligatoria faltante para crédito» y (Volver a la venta), como hoy.
Reemplazar y «Ir a documentación» de la venta siguen en la página de subida.
```

## 9. Plan de implementación por tandas

Cada tanda es una PR, con QA a 390 y 1366 de lo que cambia, más los anchos de la matriz de STANDARD §15 donde corresponda. Las pruebas que fijan la interfaz de hoy se actualizan en la tanda que las alcanza, conservando lo que protegen, con el motivo anotado (A-9). La previsualización se levanta en la instancia temporal de esta tarea antes de cada fusión.

| Tanda | Contenido | Depende de | Riesgo | Pruebas versionadas que cambian |
|---|---|---|---|---|
| **0. Compartido** (coordinador) | Promover el «Detalle con acción principal» de `venta-detalle.css` a `erp-detalle`. Un helper de presentación del nombre del cliente («Apellido, Nombre» y documento). Helpers `*Ui.cs` de textos de estados de crédito, documento y prioridad. Una sola lista de medios de pago para las vistas. Una regla única de foco. Un par de colores de peligro a 7:1. `min-block-size` en `input-erp` y `btn-erp-*`. Registro en el catálogo | A-1 | Bajo | `ListadosDolaresUiContractTests`, si toca formatos; el catálogo de componentes; harness `e2e-js` |
| **1. Textos, enlaces, confirmaciones y nombre** | S-16 completo. B-16 (nombre de pila) con su prueba de mapeo. Los enlaces que faltan: ficha ↔ ficha de mora, el crédito como enlace en la ficha de mora y en la cartera, alertas → ficha, `#referencias-card` → Datos, «Volver al crédito» en Adelantar. Confirmación en Ejecutar proceso, Marcar incumplida y Verificar. Menú de fila con `.erp-menu[popover]`. Ocultar lo que no se puede usar. `TempData` Warning e Info visibles. El destino del aviso de mora de la venta, a la ficha del cliente. Los documentos de esta carpeta (A-12) | 0 | Bajo a medio: B-16 llega a una pantalla de Ventas | `MoraAlertasLogsUiContractTests` (hoy prohíbe enlaces a la ficha), `mora-confirmaciones.spec.js`, `CreditoDetailsUiContractTests` (textos quitados), `ClienteReferenciaUiContractTests`, `ReferenciasCreditoUiContractTests`, `ConfigurarVentaUiContractTests`, `CreditoUiQueryServiceTests` (orden), las de Documentación que leen el nombre; una prueba nueva del mapeo del nombre y una del destino del aviso de mora |
| **2. Cobro en contexto** | S-01: panel «Cobrar» desde la ficha y el detalle, con los datos de `PanelCliente` y la lectura del estado de la caja; desde la bandeja, con la tanda 4. «Cobrar cuota del acuerdo» aparte. S-05 y S-06. La escala legible en Créditos. A-11 (escala y textos de la configuración de la venta). B-9 antes de habilitar el panel como camino principal | 0, 1, B-9 | **Medio-alto**: pantallas de dinero; ningún POST ni cálculo cambia | `credito-adelanto-pago-multiple.spec.js`, `credito-pago-cuota-individual.spec.js` (título y `data-pago-*` se conservan), `credito-pago-cuota-returnurl.spec.js`, `credito-punitorio-detalle.spec.js`, `credito-detalle-cuota-angosto.spec.js`, `CreditoDetailsUiContractTests`, `CreditoPagoCuotaIndividualContractTests`, `CreditoPanelClienteMoraPunitorioUiContractTests`, `ConfigurarVentaUiContractTests`, `CreditoAdelantoPagoMultipleHttpTests`, `CreditoServicePagoMultipleComandoTests` (con B-9), `MoraClientesFichaUiContractTests` (cobro del acuerdo), `e2e-tx/financiero`, `e2e-js/expected-tests.json` |
| **3a. Listado y ficha** | S-07, S-10, S-12 y S-15. La escala legible en Clientes. Los diálogos de la ficha a `.erp-dialogo`, con el garante operable por teclado. Las lecturas nuevas del listado (§5.1) | 0, 2 | Medio | `ClienteDetailsTabsUiContractTests`, `ClienteDetailsResumenEjecutivoUiContractTests`, `ClienteDetailsBcraUiContractTests`, `ClienteDetailsMoraPunitorioUiContractTests`, `cliente-details-tabs.spec.js`, `cliente-aptitud-punitorio.spec.js`, `cliente-referencias-credito.spec.js`, `smoke-readonly.spec.js` (títulos que se conservan), `LandmarksNombreUnicoContractTests`, `AccesibilidadEstructuraContractTests`, `ClientesMarcadosHttpTests`, `com-xss-render.spec.js` (ids del garante), `DocumentosPorRolHttpTests`, `scripts/qa/csp-roles/escenarios/proveedor-cliente.js` |
| **3b. Formulario único** | S-09: alta y edición en un parcial; `Create_tw` redirige | 3a, A-7 | Alto | `ClienteWizardUiContractTests` (incluida la solapa `t-refs`), `cliente-wizard-nuevo.spec.js`, `cliente-form-validacion.spec.js`, `glob03b-cliente.spec.js`, `telefono-cliente.spec.js`, `localidad-buscador.spec.js` |
| **4. Cobranza y cartera** | S-02: el Panel redirige a la bandeja y Cuotas vencidas al filtro de la cartera. S-04, cartera plana. S-08, panel de gestión, con la respuesta nueva de sus POST. S-11, registro de procesos en Configuración. Alertas paginada. El panel «Cobrar» en la bandeja | 2, A-3, A-4, A-10 | Medio-alto | `MoraIndexUiContractTests`, `MoraClientesFichaUiContractTests`, `MoraAlertasLogsUiContractTests`, `ConfiguracionMoraUiContractTests`, `mora-confirmaciones.spec.js`, `pr75-mora-visual-evidence.spec.js`, smoke de `mora-index` y `mora-alertas-logs`, `smoke-readonly.spec.js` («Cartera de créditos»), `CierreTandasUiContractTests` y `ListadosDolaresUiContractTests` (Cuotas vencidas), `NavegacionModulosTests`, `credito-t3.spec.js`, `MoraClientesFichaHttpTests` (respuesta de los POST de gestión), `RutasSinVistaRetiradasHttpTests`, `FechasHoraComercialPantallasHttpTests`, `SegBajaGetSinEfectosHttpTests`, `CreditosDolarizadosArquitecturaTests`, `CreditoPagoCuotaIndividualHttpTests` (Cuotas vencidas), `e2e-tx/financiero/financiero.spec.js`, y los scripts de QA `csp-roles/escenarios/exportaciones.js` y `barridos.js`, `p05/p05_roles_vm.py`, `ui-stack/cierre-pantallas.js` y `p02/ensayo_venta.py` |
| **5. Documentación** | S-13 (listado plano, con el modo «un cliente» conservado), S-14 (diálogos únicos; la página de subida conservada con la escala legible), detalle con acción principal | 0, 3a, A-8 | Medio | `documento-cliente-modales.spec.js` (ids, incluido `modal-cliente-@ClienteId`), `documento-cliente-preview.spec.js`, `DocumentoClienteVistaPreviaHttpTests`, `DocumentoClienteReemplazoPermisosHttpTests`, `DocumentosPorRolHttpTests`, `DocumentacionServiceTests`; una prueba nueva del circuito venta → documentación → configuración del crédito |
| **6. Ficha única y ayuda** | S-03, ficha de mora como solapa Cobranza, con redirección. S-17, guía «¿Cómo funciona?», después de la aceptación | 3a, 4, A-2 | Alto | `ClienteDetailsTabsUiContractTests` (de 4 a 5 solapas), `MoraClientesFichaUiContractTests`, `MoraClientesFichaHttpTests`, `FechaComercialVistasHttpTests`, `FechasHoraComercialPantallasHttpTests`, `OperacionUiAccesibilidadContractTests`, `NavegacionModulosTests`, `AyudaCatalogoTests`, `cliente-aptitud-punitorio.spec.js`, `glob03b-cotizacion-ml.spec.js`, `mora-confirmaciones.spec.js`, `pr75-mora-visual-evidence.spec.js`, `E2ESeeding/MoraVisualE2ESeeder.cs`, `scripts/qa/p07/p08_extra.py` |
| **Purga** (`purga-segura`) | Acciones sin interfaz, Aprobar y Rechazar, las acciones retiradas que redirigen, páginas de respaldo que queden sin consumidor, `t-refs`, el parámetro `tab` y el JS duplicado. No entran `PanelCliente`, que alimenta el panel «Cobrar», ni la página de subida | Las anteriores, B-10 | Bajo a medio | `inventario-acciones-mutantes.json`, regenerado con `BURY_INVENTARIO_OUT`, y `AutorizacionMutantesSinEfectosHttpTests` |

**Orden:**
1. **La tanda 1 va primero:** es barata y corrige lo que más confunde, incluido el nombre de pila.
2. **La tanda 2 ataca el problema más grave** aunque la ficha todavía no esté rediseñada: «Cobrar» se suma al encabezado actual y se reubica en la 3a.
3. **La tanda 4 espera la definición de mora** (A-4).
4. **La tanda 5 va después de la 3a:** las dos tocan la ficha y comparten pruebas.

Las tandas B van aparte y en este orden:
1. B-4, por los datos sensibles;
2. B-1 y B-2, los permisos de cobro;
3. B-9, antes de la tanda 2;
4. B-18, B-17 y B-7, en Mora;
5. el resto.

## 10. Pruebas y QA por tanda

- **Durante el desarrollo:** el build y las clases de prueba de lo tocado, filtradas por nombre. La suite completa la corre el CI.
- **Harness `e2e-js`:** entero antes del push cuando la tanda toca componentes, textos o atributos compartidos (tandas 0, 1 y 2).
- **QA visual:** solo las pantallas que cambió la tanda, a 390 y 1366, y en las pantallas de trabajo también a 768, 1920 y zoom de 150 y 200 %. Con los roles que las usan: Administrador, Gerente, Vendedor, Cajero y Contador.
- **Accesibilidad:** axe sin violaciones, recorrido con teclado de cada diálogo y menú nuevo, letra grande del navegador en los listados, y colores forzados en los campos.
- **Medidas que se repiten en la previsualización:** las tareas de [diagnostico.md](diagnostico.md) §9. Se informa lo medido contra lo estimado.
- **Datos:** la base descartable de esta tarea. Lo que cambia dinero se ejecuta solo ahí.

## 11. Criterios de aceptación

1. **Letra:**
   - ningún texto operativo bajo 13 px;
   - pastillas y encabezados de tabla de 13; etiquetas de campo, ayudas y errores de 14; celdas de 15; texto, campos y botones de 16;
   - medido a 1366 en cada pantalla rediseñada.
2. **Controles:** de 40 px o más, y de 44 en la acción principal y con puntero grueso.
3. **Cobro:**
   - desde la ficha de un cliente con deuda se cobra en 3 clics y 2 pantallas, con la caja a la vista antes de cargar nada;
   - el botón dice el importe;
   - un importe inválido se marca junto al campo y la vista previa no queda vieja;
   - las cuotas de un acuerdo se cobran con su formulario, y el pago múltiple frena con el historial de punitorio incompleto.
4. **Cobranza:**
   - la bandeja muestra filas sin desplazar a 1366;
   - Créditos y Cobranza muestran la misma deuda, o el nombre de cada cifra dice qué cuenta;
   - un pago se ve en la bandeja apenas se registra (B-17).
5. **Nombres:** el cliente se ve como «Apellido, Nombre» en las cuatro pestañas.
6. **Teclado:** «Límites por puntaje» (donde quede), el menú de fila y el garante pasan la prueba de teclado; axe sin violaciones en las pantallas rediseñadas.
7. **Funciones y permisos:** ninguna función se pierde, y quién puede hacer cada cosa no cambia sin una decisión (A-6, B-4). Cada función que se mueve está en la matriz (§6) y en el mapa (§4).
8. **Sin cambios funcionales:** ningún POST ni cálculo cambia sin una decisión del bloque B.
9. **Responsive:** sin desborde horizontal a 320 px, ni con la letra del navegador en grande.
10. **Estado:** `UI-REFACTOR-STATUS.md` actualizado por cada tanda, y tu aceptación sobre la previsualización.

## 12. Riesgos

- **Dinero.** El panel «Cobrar» y el detalle con una acción tocan pantallas de cobro.
  - **Mitigación:** se reutilizan los endpoints actuales, no cambian los POST, y la vista previa sigue siendo la del servidor. Las cuotas de un acuerdo van por su propio POST, y B-9 iguala el freno del historial de punitorio.
  - **Pruebas:** la financiera y la de pago múltiple en cada tanda.
- **Contratos de prueba.** Unas 40 pruebas leen el Razor y unas 20 specs fijan la interfaz. Sin A-9 no se puede avanzar; con A-9, cada cambio se anota.
- **Tamaño.** Son siete tandas más la purga. La 3b y la 6 son las de más riesgo y pueden esperar a que estén aceptadas las anteriores.
- **Lecturas nuevas.** §5.1 lista las consultas y los cambios de contrato. Cada uno va con su prueba, en su tanda.
- **Definición de mora.** La recomendación conserva las dos cifras, cada una con su nombre. Si elegís que la bandeja lea las cuotas, es un cambio funcional: una consulta nueva y filas sin alerta, y la tanda 4 pasa a riesgo alto.
