/* Configuración: lo común a sus secciones. Solo presentación: aviso de cambios sin guardar, mensajes junto al campo (con un
   único anunciador para lectores de pantalla), aviso antes de que Esc cierre una ventana con lo escrito y secciones plegadas
   que se abren si adentro hay un error. No calcula importes ni cambia reglas: valida el servidor.
   Lo propio de cada grupo está en configuracion-pagos.js, credito-personal-config.js y configuracion-datos.js; esos scripts
   vuelven a dibujar con «input», «change» y «cfg:restablecido» (después de «Descartar»). */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

    // ── Cambios sin guardar: <form data-cfg-form> con <div data-cfg-barra> ──
    function estado(form) {
        return Array.from(new FormData(form))
            .filter(function (par) { return par[0] !== '__RequestVerificationToken'; })
            .map(function (par) { return par[0] + '=' + par[1]; })
            .sort()
            .join('&');
    }

    $$('form[data-cfg-form]').forEach(function (form) {
        var barra = form.querySelector('[data-cfg-barra]');
        var texto = barra && barra.querySelector('[data-cfg-estado]');
        if (!texto) return; // solo lectura
        var descartar = barra.querySelector('[data-cfg-descartar]');
        // El servidor devolvió el formulario con errores: lo que se ve todavía no está guardado.
        var rechazado = form.getAttribute('data-cfg-rechazado') === 'si';
        var inicial = estado(form);
        var enviando = false;

        function hayCambios() {
            return rechazado || estado(form) !== inicial;
        }

        function pintar() {
            var pendiente = hayCambios();
            barra.toggleAttribute('data-pendiente', pendiente);
            var mensaje = pendiente ? 'Hay cambios sin guardar' : 'Sin cambios pendientes';
            if (texto.textContent !== mensaje) texto.textContent = mensaje;
            if (descartar) descartar.hidden = !pendiente || rechazado;
        }

        form.addEventListener('input', pintar);
        form.addEventListener('change', pintar);
        form.addEventListener('reset', function () {
            // «Descartar» se oculta al quedar sin cambios: el foco pasa al estado de la barra en lugar de perderse.
            var focoEnDescartar = descartar && document.activeElement === descartar;
            window.setTimeout(function () {
                limpiar(form);
                pintar();
                if (focoEnDescartar) {
                    texto.tabIndex = -1;
                    texto.focus();
                }
                form.dispatchEvent(new CustomEvent('cfg:restablecido', { bubbles: true }));
            }, 0);
        });
        // Burbuja: corre después de la validación cliente; un envío cancelado conserva el aviso.
        document.addEventListener('submit', function (e) {
            if (e.target === form && !e.defaultPrevented) enviando = true;
        });
        form.addEventListener('click', function (e) {
            if (e.target.closest('[data-cfg-salir]')) enviando = true;
        });
        window.addEventListener('pageshow', function () { enviando = false; });
        window.addEventListener('beforeunload', function (e) {
            if (!enviando && hayCambios()) {
                e.preventDefault();
                e.returnValue = '';
            }
        });
        pintar();
    });

    // ── Mensajes junto al campo: <input data-cfg-validar> + <span id="{id}-error"> ──
    function destino(campo) {
        return document.getElementById(campo.id + '-error');
    }

    function mensajeDe(campo) {
        var v = campo.validity;
        if (v.patternMismatch) return campo.dataset.msgFormato;
        if (v.rangeUnderflow) return campo.dataset.msgMinimo;
        if (v.rangeOverflow) return campo.dataset.msgMaximo;
        if (v.badInput) return 'Ingresá un número.';
        if (v.valueMissing) return 'Completá este dato.';
        return campo.validationMessage;
    }

    // Un único anunciador para la página (Modern Web Guidance, accessible-error-announcement): un mensaje que aparece al
    // salir de un campo se lee un momento después, sin pisar el nombre del campo siguiente. Los mensajes junto al campo no
    // son regiones vivas: una región que aparece, en lugar de cambiar, no se anuncia de forma fiable.
    var anunciador = document.createElement('div');
    anunciador.className = 'sr-only';
    anunciador.setAttribute('aria-live', 'polite');
    anunciador.setAttribute('data-cfg-anunciador', '');
    document.body.appendChild(anunciador);
    var demora;
    var anunciado = null;
    function anunciar(campo, texto) {
        window.clearTimeout(demora);
        anunciador.textContent = '';
        anunciado = texto ? campo : null;
        if (texto) demora = window.setTimeout(function () { anunciador.textContent = texto; }, 500);
    }

    function marcar(campo, avisar) {
        var caja = destino(campo);
        if (!caja) return;
        var valido = campo.validity.valid;
        if (valido) campo.removeAttribute('aria-invalid');
        else campo.setAttribute('aria-invalid', 'true');
        var mensaje = valido ? '' : (mensajeDe(campo) || campo.validationMessage);
        var nuevo = mensaje && caja.textContent !== mensaje;
        caja.textContent = mensaje;
        if (avisar && nuevo) {
            var rotulo = campo.labels && campo.labels[0] ? campo.labels[0].textContent.replace(/\s+/g, ' ').trim() : '';
            anunciar(campo, (rotulo ? rotulo + ': ' : '') + mensaje);
        } else if (valido && anunciado === campo) {
            // Corregido: el anuncio no queda para quien recorra la página después.
            anunciar(null, '');
        }
    }

    function limpiar(form) {
        $$('[data-cfg-validar]', form).forEach(function (campo) {
            campo.removeAttribute('aria-invalid');
            var caja = destino(campo);
            if (caja) caja.textContent = '';
        });
    }

    // Mientras se está pulsando algo, el mensaje no se escribe todavía: al aparecer correría lo de abajo y el clic se perdería.
    // Se escribe al soltar; el envío lo marca igual (evento "invalid").
    var pulsando = false;
    var pendientes = [];
    document.addEventListener('pointerdown', function () { pulsando = true; }, true);
    ['pointerup', 'pointercancel'].forEach(function (tipo) {
        document.addEventListener(tipo, function () {
            window.setTimeout(function () {
                pulsando = false;
                pendientes.splice(0).forEach(function (campo) { marcar(campo, true); });
            }, 0);
        }, true);
    });

    $$('[data-cfg-validar]').forEach(function (campo) {
        campo.addEventListener('change', function () {
            if (pulsando) pendientes.push(campo);
            else marcar(campo, true);
        });
        campo.addEventListener('input', function () {
            if (campo.hasAttribute('aria-invalid') && campo.validity.valid) marcar(campo);
        });
        campo.addEventListener('invalid', function (e) {
            // Reemplaza el globo del navegador por el texto junto al campo; el foco va al primero inválido.
            e.preventDefault();
            marcar(campo);
            var primero = campo.form.querySelector('[data-cfg-validar]:invalid');
            if (primero === campo) campo.focus();
        });
    });

    // Lo que rechazó el servidor se anuncia como inválido, igual que lo que rechaza el navegador.
    $$('.input-validation-error').forEach(function (campo) { campo.setAttribute('aria-invalid', 'true'); });

    // ── Ventanas: Esc no descarta lo escrito sin avisar ──
    // «Cancelar» es una elección; Esc puede ser un descuido. Con algo escrito (o con lo que devolvió el servidor rechazado), Esc
    // pregunta con la confirmación común antes de cerrar (Modern Web Guidance, dialog: interceptar «cancel»). Una segunda Esc
    // seguida el navegador puede cerrarla igual (el evento llega sin poder cancelarse): ahí no se pregunta, para no dejar una
    // confirmación sobre una ventana que ya se cerró.
    function valoresDe(dialogo) {
        return $$('input, select, textarea', dialogo)
            .filter(function (c) { return c.type !== 'hidden' && !c.disabled; })
            .map(function (c) { return c.type === 'checkbox' || c.type === 'radio' ? String(c.checked) : c.value; })
            .join('\u0001');
    }
    $$('dialog.erp-dialogo').forEach(function (dialogo) {
        var alAbrir = null;
        var conRechazo = !!dialogo.querySelector('.input-validation-error, [data-cfg-rechazo]');
        function registrar() { alAbrir = dialogo.open ? valoresDe(dialogo) : null; }
        // Algunos diálogos se completan por script justo antes de abrirse: el observador corre después de ese llenado.
        new MutationObserver(registrar).observe(dialogo, { attributes: true, attributeFilter: ['open'] });
        if (dialogo.open) registrar();
        dialogo.addEventListener('close', function () { conRechazo = false; });
        dialogo.addEventListener('cancel', function (e) {
            if (!e.cancelable || !window.TheBury || typeof TheBury.confirmAction !== 'function') return;
            if (!conRechazo && (alAbrir === null || valoresDe(dialogo) === alAbrir)) return;
            e.preventDefault();
            TheBury.confirmAction('Lo que escribiste en esta ventana todavía no se guardó. Si la cerrás, se pierde.', function () {
                dialogo.close();
            }, { title: 'Cerrar sin guardar', confirmLabel: 'Cerrar sin guardar', cancelLabel: 'Seguir escribiendo' });
        });
    });

    // ── Un error dentro de una sección plegada la abre ──
    function abrirSecciones(campo) {
        for (var d = campo.closest('details'); d; d = d.parentElement && d.parentElement.closest('details')) d.open = true;
    }
    document.addEventListener('invalid', function (e) { abrirSecciones(e.target); }, true);
    $$('form[data-cfg-rechazado="si"]').forEach(function (form) {
        $$('.input-validation-error, .field-validation-error', form).forEach(abrirSecciones);
    });
})();
