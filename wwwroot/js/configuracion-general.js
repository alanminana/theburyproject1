/* Configuración: lo común a sus secciones. Solo presentación: aviso de cambios sin guardar, mensajes junto al campo y
   secciones plegadas que se abren si adentro hay un error. No calcula importes ni cambia reglas: valida el servidor.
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
        form.addEventListener('reset', function () { window.setTimeout(function () { limpiar(form); pintar(); form.dispatchEvent(new CustomEvent('cfg:restablecido', { bubbles: true })); }, 0); });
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

    function marcar(campo) {
        var caja = destino(campo);
        if (!caja) return;
        var valido = campo.validity.valid;
        if (valido) campo.removeAttribute('aria-invalid');
        else campo.setAttribute('aria-invalid', 'true');
        caja.textContent = valido ? '' : (mensajeDe(campo) || campo.validationMessage);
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
                pendientes.splice(0).forEach(marcar);
            }, 0);
        }, true);
    });

    $$('[data-cfg-validar]').forEach(function (campo) {
        campo.addEventListener('change', function () {
            if (pulsando) pendientes.push(campo);
            else marcar(campo);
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

    // ── Un error dentro de una sección plegada la abre ──
    function abrirSecciones(campo) {
        for (var d = campo.closest('details'); d; d = d.parentElement && d.parentElement.closest('details')) d.open = true;
    }
    document.addEventListener('invalid', function (e) { abrirSecciones(e.target); }, true);
    $$('form[data-cfg-rechazado="si"]').forEach(function (form) {
        $$('.input-validation-error, .field-validation-error', form).forEach(abrirSecciones);
    });
})();
