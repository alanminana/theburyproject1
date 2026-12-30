---
name: manual-usuario
description: "Manual de usuario y ayuda interactiva de TheBuryProject: escribe las guías de un módulo (artículo por tarea, «Mostrame cómo hacerlo» con Driver.js, lista «¿Qué querés hacer?», capturas), las adapta después de un rediseño y audita la cobertura. Usar con 'manual-usuario <módulo>', 'manual-usuario actualizar [módulo]' o 'manual-usuario auditar', y siempre que un cambio toque textos, botones, campos o anclas de una pantalla que tiene guía."
argument-hint: "<módulo> | actualizar [módulo] | auditar"
---

# /manual-usuario

Documentación para el usuario final dentro del ERP: una guía por tarea, escrita una vez y mostrada en el centro (`/Ayuda`), el buscador, el diálogo «¿Cómo funciona?» de la pantalla y el manual para imprimir. Decisiones y arquitectura: `docs/ui/ayuda/manual-usuario/propuesta.md`. Procedimiento técnico detallado (catálogo, parciales, recorridos, capturas, impresión): `docs/ui/ayuda/como-agregar-una-guia.md`. Regla general: `docs/ui/ERP-UI-STANDARD.md` §15 bis.

Registro del trabajo, que se actualiza en cada corrida:

- `docs/ui/ayuda/manual-usuario/cobertura.md`: matriz `| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Sin datos | Pendiente |` por módulo, con el motivo de cada tarea sin recorrido;
- `docs/ui/ayuda/manual-usuario/lista-de-tareas.md`: **la lista de tareas por módulo, a consultar siempre** antes de elegir qué hacer. Se genera desde la matriz con `npm run ayuda:lista` y no se edita a mano; una tarea se tacha con guía, recorrido, probada con datos y probada sin datos;
- `docs/ui/ayuda/manual-usuario/bitacora.md`: qué se hizo, con PR, commits y decisiones;
- `docs/ui/ayuda/manual-usuario/usabilidad.md`: problemas de la pantalla encontrados al escribir. Se informan aparte y no se corrigen dentro de la tarea de ayuda.

## Límites (no negociables)

- No cambia reglas de negocio, permisos, procesos financieros ni el diseño de una pantalla. Solo agrega anclas `data-ayuda-ancla` y el diálogo de ayuda.
- La guía describe la pantalla **tal como es hoy**. No tapa un problema de diseño con texto: lo anota en `usabilidad.md`.
- Nada de datos reales (el repositorio es público): ejemplos y capturas, solo con la base de prueba y nombres inventados.
- Simplicidad antes que cantidad: menos pasos, frases cortas, una acción por paso.

## Cómo se escribe

- Español rioplatense en voseo, natural y breve, orientado a la tarea: «Tocá», «Elegí», «Escribí».
- Los nombres de la pantalla, **exactos** (mayúsculas incluidas), entre «» y en `<strong>`: `<strong>«Guardar Usuario»</strong>`. Así los controla `AyudaRotulosTests`. Lo que no es un nombre de la pantalla (un ejemplo, una explicación) no lleva `<strong>«…»</strong>`.
- Sin términos técnicos. Si la pantalla muestra uno («RBAC», «Username», una clave de permiso), la guía no lo repite y se anota en `usabilidad.md`.
- Plantilla del parcial (`Views/Ayuda/Guias/<Modulo>/_<Tarea>.cshtml`, con el comentario Razor de clave y fuentes arriba):
  1. Para qué sirve, en una línea (`<p class="lp-lead">`).
  2. Pasos numerados (`<ol class="lp-pasos">`), uno por acción.
  3. «Importante» (`<p class="lp-aviso">`) solo si evita un error real: algo que no se deshace, dinero o permisos.
  4. «Si algo no sale», solo si hay mensajes del sistema frecuentes, con el mensaje tal cual y qué hacer.
- El botón «Mostrame cómo hacerlo» no se escribe en el parcial: lo agregan el diálogo y la página de la guía cuando la guía tiene un recorrido de tarea.
- Antes de escribir, leer el código real de la pantalla (vista, JS, controller y permisos). Nunca describir desde la memoria ni desde otra guía.

## Recorridos «Mostrame cómo hacerlo»

Un recorrido de tarea (`RecorridoAyuda` con algún paso `Tocar` o `Completar`) acompaña al usuario sobre la pantalla real. Motor: `wwwroot/js/erp-recorrido.js`, con sus pruebas en `e2e-js/ayuda-recorrido-tarea.spec.js`.

- `Mirar`: explica y se avanza con «Siguiente». `Tocar`: avanza cuando el usuario toca lo señalado (el globo no muestra «Siguiente»); tiene que **abrir** algo (una ventana, una pestaña, la pantalla siguiente), nunca guardar, confirmar ni borrar (lo exige `AyudaRotulosTests`). `Completar`: el usuario escribe o elige y sigue con «Siguiente».
- `Opcional: true` cuando el elemento depende del permiso o del estado. Un paso obligatorio espera 6 segundos a que aparezca; si no aparece, el recorrido avisa y termina con el enlace a la guía.
- Recorridos de más de una página: `Pantalla` en cada paso de la pantalla siguiente. El recorrido sigue allá solo si el usuario llega en los 10 minutos siguientes.
- El último paso señala el botón de guardar y dice que el recorrido termina ahí. Durante el recorrido no se envía ningún formulario.
- **Cada función de la matriz tiene su recorrido** (decisión del propietario, 2026-12-30). Lo que no se deshace (eliminar, dar de baja, cancelar, copiar encima) y lo que afecta a muchos registros: el recorrido acompaña hasta el botón final, no lo toca y lo dice. Una consulta: el recorrido muestra dónde mirar (buscador, filtros, pestañas). Solo queda sin recorrido lo que técnicamente no puede tenerlo (una página sin sesión, por ejemplo), con el motivo en la matriz.
- Una función es lo que empieza con un botón distinto: «Crear, editar o dar de baja» son tres recorridos. Una guía con varias funciones lleva el recorrido principal en `Recorrido` y los demás en `OtrosRecorridos`. Cada recorrido pertenece a una sola guía y su título es el nombre corto de la tarea, porque es el rótulo del botón cuando la guía ofrece varios.
- `PermisosTarea`: los permisos de la tarea cuando la pantalla pide menos (dar de baja pide el de borrar). Hacen falta todos; uno u otro es un permiso con `AccionAlternativa`, como en `[PermisoRequerido]`. Sin ellos, el recorrido no se ofrece.
- `Requisito`: si el recorrido trabaja sobre algo ya cargado (una orden, un cliente con crédito, una caja abierta), qué tiene que haber antes y el recorrido que lo crea: `new("al menos una orden de compra", "orden-de-compra")`. El aviso «No encuentro…» lo nombra y ofrece ese recorrido. Todo recorrido se prueba también sobre una base nueva sin datos (`-SinDatos`): llega al final o avisa qué falta.
- La pantalla de inicio del recorrido no puede necesitar un id: el centro de ayuda arma la dirección sin él. Si la tarea empieza en una operación concreta, el recorrido empieza en el listado (como los de Cajas, que empiezan en `Caja/Index`) o queda propuesto en la matriz.
- Pestañas de una misma pantalla: el paso que toca la pestaña es `Navega`. Desde la ayuda, el recorrido empieza en la pestaña siguiente solo si el enlace no está o es la página actual (`aria-current="page"`), así que una lista «Todos» que también muestra el botón del paso siguiente empieza por el principio.
- De 2 a 7 pasos. Anclas: un `#id` estable que ya existe o `data-ayuda-ancla="<modulo>-<elemento>"` en el elemento real. Nunca clases ni posiciones.
- `PermisosPantalla`: los mismos `[PermisoRequerido]` que la pantalla de inicio. Lo comprueba `AyudaCatalogoTests`.

## `/manual-usuario <módulo>`

1. **Relevar.** Leer pantallas, vistas, JS, controllers y permisos del módulo. Listar las tareas con los nombres exactos de la pantalla, los permisos y lo que no se deshace. Actualizar la sección del módulo en `cobertura.md`.
2. **Planificar.** Decidir qué tareas llevan recorrido, con su motivo. No se pide aprobación de rutina: se elige lo recomendado y se sigue.
3. **Escribir.** Un parcial por tarea con la plantilla. Registrar las guías y los recorridos en `Helpers/Ayuda/Modulos/Ayuda<Modulo>.cs` (clase estática del módulo, que `CatalogoAyuda` junta) y el módulo en `CatalogoAyuda.Modulos`.
4. **Conectar.** Agregar las anclas en las vistas y el diálogo `_Ayuda<Modulo>.cshtml` de la pantalla con las tareas (`PestanaAyuda`, con `Grupo` si hay más de un tema). Con más de cuatro tareas el diálogo muestra solo la lista «¿Qué querés hacer?».
5. **Capturas.** Sembrar datos inventados si hacen falta (seeders de E2E, solo en bases `_Preview` o en el CI), agregar la captura en `e2e-ayuda/capturas.spec.js` y en la guía, y generarlas con `npm run ayuda:capturas`.
6. **Validar**, proporcional a lo cambiado:
   - build y `AyudaCatalogoTests`, `AyudaRotulosTests`, `AyudaManualHttpTests`, `AyudaModulosEjemplosTests`;
   - `npm run ayuda:recorridos` contra una instancia sintética, con `RECORRIDOS=<claves>` para acotar: recorre cada recorrido de punta a punta a 1366 y a 390 y deja el informe en `qa-evidence/ayuda/`;
   - el harness `e2e-js` completo si cambió el motor, el diálogo o el CSS compartido;
   - QA en navegador sobre una instancia propia con datos de prueba, en 390 y 1366 (más 768 y 1920 si cambió el diálogo): el diálogo, cada artículo contra su pantalla y cada recorrido de punta a punta, también con Esc dentro de una ventana;
   - lo que no se pudo comprobar queda «Parcial» o «No» en la columna Verificado de la matriz, nunca «Sí».
7. **Registrar.** Actualizar `cobertura.md`, regenerar `lista-de-tareas.md` (`npm run ayuda:lista`) y `bitacora.md` (y `usabilidad.md` si apareció algo). Integrar según `AGENTS.md` (por tandas).

## `/manual-usuario actualizar [módulo]`

Después de un cambio o un rediseño de pantalla. La guía se **adapta**; solo se reescribe la tarea cuyo flujo cambió.

1. Correr `AyudaRotulosTests` y `AyudaCatalogoTests`: listan los nombres y las anclas que ya no existen.
2. Leer la pantalla nueva y corregir solo esos pasos. Si cambió el orden o el flujo de una tarea, reescribir ese artículo y su recorrido.
3. Revisar a mano lo que la prueba no ve: un nombre que sigue existiendo pero ahora es de otra cosa, un paso nuevo, un permiso distinto.
4. Regenerar las capturas de las pantallas cambiadas (`npm run ayuda:capturas:revisar` las lista) y correr el recorrido de punta a punta.
5. Si el cambio va en una PR de pantalla, la guía adaptada viaja en la misma PR.

## `/manual-usuario auditar`

Comparar `cobertura.md` con el catálogo: tareas sin artículo, guías fuera de la matriz, recorridos sin motivo, capturas más viejas que su pantalla y filas «Verificado: Sí» sin evidencia. Dejar el informe en `bitacora.md` con fecha y proponer el siguiente módulo por uso diario.
