/*
 * tesoreria-nueva-cuenta.js — «+ Crear otra cuenta» (S-03, P-08): crear una cuenta de pago (origen de fondos) desde el pago o el
 * adelanto sin salir, y dejarla elegida. Marcado y permisos: Views/Tesoreria/_NuevoOrigenDialogo.cshtml.
 *
 * - El diálogo llega en un <template> (el botón está dentro del formulario del pago y un formulario no puede ir dentro de otro): al
 *   cargar, se copia al final de <body>. Lo abre y lo cierra shared-ui.js (data-dialogo-abrir, data-dialogo-cerrar); el foco al
 *   primer campo (autofocus), Esc y la vuelta del foco al botón los resuelve el navegador. Cerrar sin guardar conserva lo escrito
 *   para la próxima vez, como los demás diálogos del ERP.
 * - Código (D10 B): mientras la persona no lo escriba, se sugiere a partir del nombre con las reglas de TesoreriaService (empieza con
 *   letra o número; letras, números, guion y guion bajo; hasta 30). Si lo borra, se vuelve a sugerir.
 * - Guardar: POST a Tesoreria/Guardar con X-Requested-With. Responde { success: true, id, nombre } o { success: false, errors: {
 *   Campo: [...], "": [...] } }: cada error junto a su campo y todos arriba, con un enlace a cada campo. Antes de enviar solo se
 *   avisa lo que falta completar; el servidor valida todo. Botón ocupado y un solo envío a la vez; mientras guarda no se cierra.
 * - Con éxito: la cuenta se agrega al <select> con el id de data-tes-nueva-cuenta (arriba, después de «Elegí…»), queda elegida, el
 *   select avisa con change, el diálogo se cierra, el foco va al select y la región data-tes-nueva-cuenta-aviso lo anuncia. Si el
 *   select no está (no había cuentas activas), se recarga la página.
 * - Tanda 7 de Proveedores, «Cuentas de pago» de «Pagos hechos» (dialog[data-tes-nueva-cuenta-pagina]): el mismo diálogo da de alta y
 *   edita, y se envía como una página (sin X-Requested-With). Antes de enviar se avisa lo que falta y el botón queda ocupado; el servidor
 *   vuelve a la lista con el aviso o dibuja otra vez este diálogo con lo escrito y su error (data-tes-nueva-cuenta-resumen, con el foco).
 *   Un código ya escrito (al editar o en un rechazo) no se reemplaza por el sugerido. Cancelar la edición vuelve a los datos guardados.
 *   dialog[data-tes-nueva-cuenta-al-cargar] se abre al cargar en lugar de la lista (dialog[data-dialogo-al-cargar], que shared-ui.js
 *   abriría), y la lista se abre al cerrarlo, con el foco en su botón. Abrir las dos sin que la persona toque nada las agrupa: un solo
 *   Esc cerraría las dos (CloseWatcher).
 */
(function () {
    'use strict';

    if (window.__tesoreriaNuevaCuenta) { return; }
    window.__tesoreriaNuevaCuenta = true;

    const MSG_PERMISO = 'No tenés permiso para esta acción.';
    const MSG_SESION = 'Tu sesión venció. Recargá la página e iniciá sesión de nuevo.';
    const MSG_RED = 'No se pudo conectar con el servidor. Revisá tu conexión e intentá de nuevo.';
    const MSG_FALLA = 'No se pudo crear la cuenta. Intentá de nuevo.';
    const LARGO_CODIGO = 30;

    // Sin acentos, en mayúsculas y cada tramo de espacios o signos como un guion. Si es largo, se corta entre palabras cuando se puede.
    function sugerirCodigo(nombre) {
        const codigo = String(nombre || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toUpperCase()
            .replace(/[^A-Z0-9]+/g, '-').replace(/^-+|-+$/g, '');
        if (codigo.length <= LARGO_CODIGO) { return codigo; }
        const corte = codigo.slice(0, LARGO_CODIGO + 1).lastIndexOf('-');
        return codigo.slice(0, corte > 0 ? corte : LARGO_CODIGO).replace(/-+$/, '');
    }

    function falla(mensaje) {
        const error = new Error(mensaje);
        error.propio = true;
        return error;
    }

    // La respuesta como JSON, o un error con un mensaje que se entienda (los mismos textos que los paneles de modal-form-base.js).
    async function leer(res) {
        const accesoDenegado = res.redirected && /\/accessdenied/i.test(new URL(res.url).pathname);
        if (res.status === 403 || accesoDenegado) { throw falla(MSG_PERMISO); }
        const tipo = res.headers.get('content-type') || '';
        if (res.status === 401 || res.redirected || !tipo.includes('json')) { throw falla(MSG_SESION); }
        try {
            return await res.json();
        } catch {
            throw falla(MSG_FALLA);
        }
    }

    /** Sin select que reciba la cuenta: a la pantalla por GET (volver, del mismo sitio); recargar reenviaría un POST rechazado. */
    function irALaPantalla(volver) {
        if (volver) {
            try {
                const url = new URL(volver, window.location.href);
                if (url.origin === window.location.origin) {
                    window.location.assign(url.href);
                    return;
                }
            } catch { /* una dirección que no se entiende: se recarga */ }
        }
        window.location.reload();
    }

    function conectar(dialogo, selectId, aviso, volver) {
        const form = dialogo.querySelector('form[data-tes-nueva-cuenta-form]');
        const cuerpo = form.querySelector('[data-tes-nueva-cuenta-cuerpo]');
        const nombre = form.querySelector('[data-tes-nueva-cuenta-nombre]');
        const codigo = form.querySelector('[data-tes-nueva-cuenta-codigo]');
        const guardar = form.querySelector('[data-tes-nueva-cuenta-guardar]');
        const textoGuardar = guardar.querySelector('[data-tes-nueva-cuenta-guardar-texto]');
        const textoOriginal = textoGuardar.textContent;
        const enPagina = dialogo.hasAttribute('data-tes-nueva-cuenta-pagina');
        const esEdicion = !!form.querySelector('input[type="hidden"][name="Id"]');
        // Un código que ya vino escrito (al editar o en un rechazo del servidor) es de la persona: el nombre no lo reemplaza.
        let codigoPropio = codigo.value !== '';
        let ocupado = false;
        // El resumen que dibujó el servidor al rechazar un envío como página; al corregir o volver a enviar se va como el propio.
        let resumen = form.querySelector('[data-tes-nueva-cuenta-resumen]');

        // ── Errores: junto a cada campo (.erp-campo__error, ya en su aria-describedby) y todos arriba ──
        const grupo = campo => (campo.type === 'radio'
            ? Array.from(form.querySelectorAll(`input[type="radio"][name="${CSS.escape(campo.name)}"]`))
            : [campo]);
        const errorDe = campo => campo.closest('.erp-campo')?.querySelector('.erp-campo__error') || null;
        const etiqueta = campo => {
            const leyenda = campo.type === 'radio' ? campo.closest('fieldset')?.querySelector('legend') : null;
            const texto = leyenda || (campo.labels && campo.labels[0]);
            return (texto ? texto.textContent : campo.name).replace(/\s+/g, ' ').trim();
        };

        function limpiarCampo(campo) {
            grupo(campo).forEach(c => c.removeAttribute('aria-invalid'));
            const mensaje = errorDe(campo);
            if (mensaje) { mensaje.textContent = ''; }
        }

        function limpiarErrores() {
            if (resumen) { resumen.remove(); resumen = null; }
            form.querySelectorAll('[aria-invalid="true"]').forEach(limpiarCampo);
        }

        // items: [{ campo: elemento o null, enCampo: texto junto al campo, enResumen: texto de arriba }]
        function mostrarErrores(items) {
            limpiarErrores();
            const porCampo = new Map();
            items.forEach(item => {
                if (!item.campo) { return; }
                const clave = grupo(item.campo)[0];
                porCampo.set(clave, (porCampo.get(clave) || []).concat(item.enCampo));
            });
            porCampo.forEach((mensajes, campo) => {
                grupo(campo).forEach(c => c.setAttribute('aria-invalid', 'true'));
                const mensaje = errorDe(campo);
                if (mensaje) { mensaje.textContent = mensajes.join(' '); }
            });

            resumen = document.createElement('div');
            resumen.className = 'alert-erp alert-erp-error items-start';
            resumen.tabIndex = -1;
            resumen.setAttribute('data-tes-nueva-cuenta-resumen', '');
            const icono = document.createElement('span');
            icono.className = 'material-symbols-outlined';
            icono.setAttribute('aria-hidden', 'true');
            icono.textContent = 'error';
            const contenido = document.createElement('div');
            const titulo = document.createElement('p');
            titulo.className = 'font-semibold';
            titulo.textContent = items.length === 1 ? 'Hay un dato para revisar:' : `Hay ${items.length} datos para revisar:`;
            const lista = document.createElement('ul');
            lista.className = 'mt-1 list-disc space-y-1 pl-5';
            items.forEach(item => {
                const renglon = document.createElement('li');
                if (item.campo) {
                    const destino = item.campo.type === 'radio'
                        ? (grupo(item.campo).find(c => c.checked) || grupo(item.campo)[0])
                        : item.campo;
                    const enlace = document.createElement('a');
                    enlace.className = 'erp-enlace';
                    enlace.href = `#${destino.id}`;
                    enlace.textContent = item.enResumen;
                    enlace.addEventListener('click', e => {
                        e.preventDefault();
                        destino.focus();
                    });
                    renglon.appendChild(enlace);
                } else {
                    renglon.textContent = item.enResumen;
                }
                lista.appendChild(renglon);
            });
            contenido.append(titulo, lista);
            resumen.append(icono, contenido);
            cuerpo.prepend(resumen);
            resumen.focus();
        }

        // { Campo: [...], "": [...] }; una clave que no es un campo del diálogo (o una lista sola) va arriba.
        function erroresDelServidor(errores) {
            const porClave = Array.isArray(errores) ? { '': errores } : (errores || {});
            const campos = Array.from(form.elements).filter(c => c.name && c.type !== 'hidden');
            const items = [];
            Object.keys(porClave).forEach(clave => {
                const mensajes = [].concat(porClave[clave] || []).filter(Boolean).map(String);
                const nombreCampo = clave.split('.').pop().toLowerCase();
                const campo = clave ? campos.find(c => c.name.toLowerCase() === nombreCampo) || null : null;
                mensajes.forEach(m => items.push({ campo, enCampo: m, enResumen: m }));
            });
            if (!items.length) { items.push({ campo: null, enResumen: MSG_FALLA }); }
            mostrarErrores(items);
        }

        function ocupar(valor) {
            ocupado = valor;
            guardar.disabled = valor;
            guardar.setAttribute('aria-busy', valor ? 'true' : 'false');
            textoGuardar.textContent = valor ? 'Guardando…' : textoOriginal;
            form.querySelectorAll('[data-dialogo-cerrar]').forEach(b => { b.disabled = valor; });
        }

        function anunciar(texto) {
            if (!aviso) { return; }
            const parrafo = document.createElement('p');
            parrafo.className = 'erp-campo__ayuda';
            parrafo.textContent = texto;
            aviso.replaceChildren(parrafo);
        }

        function elegir(datos) {
            const select = document.getElementById(selectId);
            if (!(select instanceof HTMLSelectElement) || datos.id == null) {
                irALaPantalla(volver);
                return;
            }
            const valor = String(datos.id);
            const texto = String(datos.nombre || nombre.value.trim());
            if (!Array.from(select.options).some(o => o.value === valor)) {
                const primera = select.options[0];
                select.add(new Option(texto, valor), primera && primera.value === '' ? select.options[1] || null : primera || null);
            }
            select.value = valor;
            select.dispatchEvent(new Event('change', { bubbles: true }));

            ocupar(false);
            form.reset();
            codigoPropio = false;
            limpiarErrores();
            dialogo.close();
            select.focus();
            anunciar(`Creaste la cuenta ${texto}; quedó elegida.`);
        }

        async function enviar() {
            ocupar(true);
            try {
                const res = await fetch(form.action, {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
                    body: new URLSearchParams(new FormData(form)).toString()
                });
                const datos = await leer(res);
                if (datos && datos.success) {
                    elegir(datos);
                    return;
                }
                ocupar(false);
                erroresDelServidor(datos && datos.errors);
            } catch (error) {
                ocupar(false);
                mostrarErrores([{ campo: null, enResumen: error && error.propio ? error.message : MSG_RED }]);
            }
        }

        nombre.addEventListener('input', () => {
            if (codigoPropio) { return; }
            const sugerido = sugerirCodigo(nombre.value);
            if (codigo.value === sugerido) { return; }
            codigo.value = sugerido;
            limpiarCampo(codigo);
        });

        codigo.addEventListener('input', () => {
            codigoPropio = codigo.value !== '';
        });

        // Al corregir un campo, su error deja de mostrarse; el resumen se rehace en el próximo envío.
        ['input', 'change'].forEach(tipo => form.addEventListener(tipo, e => {
            if (e.target instanceof Element && e.target.getAttribute('aria-invalid') === 'true') { limpiarCampo(e.target); }
        }));

        form.addEventListener('submit', e => {
            if (e.defaultPrevented) { return; }
            if (ocupado) {
                e.preventDefault();
                return;
            }
            const faltan = [nombre, codigo].filter(c => c.validity.valueMissing);
            if (faltan.length) {
                e.preventDefault();
                mostrarErrores(faltan.map(c => ({ campo: c, enCampo: 'Completalo.', enResumen: `${etiqueta(c)}: completalo.` })));
                return;
            }
            limpiarErrores();
            if (enPagina) {
                // «Cuentas de pago»: el navegador envía el formulario y el servidor responde con la página.
                ocupar(true);
                return;
            }
            e.preventDefault();
            enviar();
        });

        // Volver con «Atrás» a una página guardada en memoria (bfcache): el botón no queda ocupado.
        window.addEventListener('pageshow', e => {
            if (e.persisted && ocupado) { ocupar(false); }
        });

        // Un rechazo del servidor dibuja lo que se escribió como valor del campo, así que form.reset() volvería a eso: lo guardado viene
        // aparte (script[data-tes-guardado]) y, al cerrar, pasa a ser el valor de partida de cada campo.
        const guardado = form.querySelector('script[data-tes-guardado]');
        function volverALoGuardado() {
            let datos;
            try { datos = JSON.parse(guardado.textContent || '{}'); } catch { return; }
            Array.from(form.elements).forEach(el => {
                if (!(el instanceof HTMLInputElement) || !(el.name.toLowerCase() in datos)) { return; }
                const valor = datos[el.name.toLowerCase()];
                if (el.type === 'checkbox') { el.defaultChecked = valor === true; }
                else if (el.type === 'radio') { el.defaultChecked = el.value === String(valor); }
                else if (el.type !== 'hidden') { el.defaultValue = valor == null ? '' : String(valor); }
            });
            guardado.remove();
        }

        // Cancelar una edición: la próxima vez se abre con los datos guardados, no con lo que se dejó a medio cambiar.
        dialogo.addEventListener('close', () => {
            if (!esEdicion || ocupado) { return; }
            if (guardado && guardado.isConnected) { volverALoGuardado(); }
            form.reset();
            limpiarErrores();
            codigoPropio = codigo.value !== '';
        });

        // Mientras guarda no se cierra: la respuesta tiene que llegar al diálogo.
        dialogo.addEventListener('cancel', e => {
            if (ocupado) { e.preventDefault(); }
        });
    }

    function iniciar(contenedor) {
        if (contenedor.hasAttribute('data-tes-nueva-cuenta-listo')) { return; }
        contenedor.setAttribute('data-tes-nueva-cuenta-listo', '');
        const plantilla = contenedor.querySelector('template[data-tes-nueva-cuenta-plantilla]');
        const boton = contenedor.querySelector('[data-dialogo-abrir]');
        if (!plantilla || !boton) { return; }
        const idDialogo = boton.getAttribute('data-dialogo-abrir');
        // El mismo select con el parcial dos veces: un solo diálogo (los ids no se repiten) que abren los dos botones.
        if (document.getElementById(idDialogo)) { return; }
        document.body.appendChild(plantilla.content.cloneNode(true));
        const dialogo = document.getElementById(idDialogo);
        if (dialogo instanceof HTMLDialogElement) {
            conectar(dialogo, contenedor.getAttribute('data-tes-nueva-cuenta'), contenedor.querySelector('[data-tes-nueva-cuenta-aviso]'),
                contenedor.getAttribute('data-tes-nueva-cuenta-volver'));
            if (dialogo.hasAttribute('data-tes-nueva-cuenta-al-cargar')) { abrirAlCargar(dialogo, boton); }
        }
    }

    // En lugar de la lista que pide abrirse al cargar (si hay), que se abre al cerrar este diálogo con el foco en el botón que lo abre.
    // Las dos abiertas a la vez sin un gesto de la persona quedan en un mismo grupo del navegador y un Esc cerraría las dos.
    function abrirAlCargar(dialogo, boton) {
        const lista = document.querySelector('dialog[data-dialogo-al-cargar]');
        if (lista instanceof HTMLDialogElement && lista !== dialogo) {
            lista.removeAttribute('data-dialogo-al-cargar'); // shared-ui.js ya no la abre al cargar
            if (lista.open) { lista.close(); }
            dialogo.addEventListener('close', () => {
                if (lista.open) { return; }
                lista.showModal();
                boton.focus();
            }, { once: true });
        }
        if (!dialogo.open) { dialogo.showModal(); }
    }

    function iniciarTodos() {
        document.querySelectorAll('[data-tes-nueva-cuenta]').forEach(iniciar);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', iniciarTodos);
    } else {
        iniciarTodos();
    }
})();
