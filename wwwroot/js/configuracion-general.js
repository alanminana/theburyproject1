/* Configuración general. Solo presentación: aviso de cambios sin guardar, mensajes junto al campo y
   vistas previas de lo que ya muestra la pantalla. No calcula importes ni cambia reglas: valida el servidor. */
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
        form.addEventListener('reset', function () { window.setTimeout(function () { limpiar(form); pintar(); refrescar(); }, 0); });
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

    // Si el campo pierde el foco porque se está pulsando Guardar, el mensaje no se escribe todavía: al aparecer
    // correría el botón y el clic se perdería. El envío lo marca igual (evento "invalid").
    var pulsandoEnvio = false;
    document.addEventListener('pointerdown', function (e) {
        pulsandoEnvio = !!e.target.closest('button[type="submit"]');
    }, true);
    document.addEventListener('pointerup', function () {
        window.setTimeout(function () { pulsandoEnvio = false; }, 0);
    }, true);

    $$('[data-cfg-validar]').forEach(function (campo) {
        campo.addEventListener('change', function () { if (!pulsandoEnvio) marcar(campo); });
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

    // ── Datos de cliente: resumen de lo que se va a guardar ──
    var activa = document.querySelector('[data-cfg-activa]');
    var dias = document.querySelector('[data-cfg-dias]');
    var resumen = document.querySelector('[data-cfg-resumen]');
    function resumirCliente() {
        if (!activa || !dias || !resumen) return;
        var n = dias.value.trim();
        var mensaje = !activa.checked
            ? 'Aviso desactivado: no se pide revisar los datos de los clientes.'
            : (n && dias.validity.valid
                ? 'Se avisa cuando un cliente lleva más de ' + n + (n === '1' ? ' día' : ' días') + ' sin que se editen sus datos.'
                : 'Ingresá la cantidad de días para ver cuándo se avisa.');
        resumen.dataset.estado = activa.checked ? 'activo' : 'apagado';
        var texto = resumen.querySelector('[data-cfg-resumen-texto]');
        if (texto.textContent !== mensaje) texto.textContent = mensaje;
    }

    // ── Rentabilidad: escala de clasificación ──
    var escala = document.querySelector('[data-cfg-escala]');
    var formato = new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 });
    function dibujarEscala() {
        if (!escala) return;
        var bajo = document.querySelector('[data-cfg-bajo]').valueAsNumber;
        var alto = document.querySelector('[data-cfg-alto]').valueAsNumber;
        var aviso = document.querySelector('[data-cfg-escala-aviso]');
        var completo = !isNaN(bajo) && !isNaN(alto) && bajo >= 0 && bajo <= 100 && alto >= 0 && alto <= 100;
        var ordenado = completo && bajo < alto;
        aviso.hidden = !completo || ordenado;
        // Con un rango inválido la leyenda diría algo imposible: se oculta hasta corregirlo.
        document.querySelector('[data-cfg-leyenda]').hidden = completo && !ordenado;
        if (!ordenado) return;

        function tramo(nombre, x, ancho) {
            var rect = escala.querySelector('[data-cfg-tramo="' + nombre + '"]');
            rect.setAttribute('x', x);
            rect.setAttribute('width', ancho);
        }
        tramo('bajo', 0, bajo);
        tramo('medio', bajo, alto - bajo);
        tramo('alto', alto, 100 - alto);
        $$('[data-cfg-valor-bajo]').forEach(function (el) { el.textContent = formato.format(bajo) + ' %'; });
        $$('[data-cfg-valor-alto]').forEach(function (el) { el.textContent = formato.format(alto) + ' %'; });
    }

    // ── Prefijos: el ejemplo sigue lo tipeado (el servidor guarda en mayúsculas y vacío = original) ──
    function ejemplificar(campo) {
        var salida = document.getElementById(campo.id + '-ejemplo');
        if (!salida) return;
        var prefijo = campo.value.trim().toUpperCase() || campo.dataset.defecto;
        salida.textContent = prefijo + salida.dataset.sufijo;
    }

    function refrescar() {
        resumirCliente();
        dibujarEscala();
        $$('[data-cfg-prefijo]').forEach(ejemplificar);
    }

    document.addEventListener('input', refrescar);
    document.addEventListener('change', refrescar);
    refrescar();

    // ── Recálculo: una sola operación por vez (vista previa y ejecución son formularios distintos) ──
    var acciones = document.querySelector('[data-cfg-recalculo]');
    if (acciones) {
        var ocupado = document.querySelector('[data-cfg-ocupado]');
        // Misma recuperación que el guard compartido (shared-ui.js): si el envío se corta sin navegar, se rehabilita
        // sin reenviar nada y la persona decide si reintenta (ejecutar vuelve a pedir confirmación).
        var salvaguarda = 0;
        function liberar() {
            if (acciones.dataset.enviando !== '1') return;
            window.clearTimeout(salvaguarda);
            delete acciones.dataset.enviando;
            ocupado.textContent = '';
            $$('button[type="submit"]', acciones).forEach(function (b) { b.disabled = false; });
        }
        document.addEventListener('submit', function (e) {
            if (!acciones.contains(e.target) || e.defaultPrevented) return; // confirmación pendiente
            if (acciones.dataset.enviando === '1') { e.preventDefault(); return; }
            acciones.dataset.enviando = '1';
            ocupado.textContent = e.target.elements.preview.value === 'true'
                ? 'Calculando la vista previa. No cierres la página.'
                : 'Recalculando y guardando los puntajes. No cierres la página.';
            window.setTimeout(function () {
                $$('button[type="submit"]', acciones).forEach(function (b) { b.disabled = true; });
            }, 0);
            salvaguarda = window.setTimeout(liberar, 20000);
        });
        window.addEventListener('offline', liberar);
        window.addEventListener('online', liberar);
        window.addEventListener('pageshow', function (e) { if (e.persisted) liberar(); });
    }
})();
