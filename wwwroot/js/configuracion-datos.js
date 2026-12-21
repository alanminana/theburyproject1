/* Configuración → Datos y documentos (Datos de cliente, Prefijos). Solo presentación: valida el servidor.
   Lo común (cambios sin guardar, mensajes junto al campo) está en configuracion-general.js. */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

    // Lo que rechazó el servidor se anuncia como inválido, igual que lo que rechaza el navegador.
    $$('.input-validation-error').forEach(function (campo) { campo.setAttribute('aria-invalid', 'true'); });

    // ── Datos de cliente: resumen de lo que se va a guardar ──
    var activa = document.querySelector('[data-cfg-activa]');
    var dias = document.querySelector('[data-cfg-dias]');
    var resumen = document.querySelector('[data-cfg-resumen]');
    function resumirCliente() {
        if (!activa || !dias || !resumen) return;
        var n = dias.value.trim();
        var mensaje = !activa.checked
            ? 'El aviso está desactivado: no se pide revisar los datos de ningún cliente.'
            : (n && dias.validity.valid
                ? 'Al buscar en Ventas o abrir en Clientes a alguien cuya ficha no se guarda hace más de ' + n + (n === '1' ? ' día' : ' días') + ', aparece un aviso para revisarla.'
                : 'Ingresá la cantidad de días para ver cuándo se avisa.');
        resumen.dataset.estado = activa.checked ? 'activo' : 'apagado';
        var texto = resumen.querySelector('[data-cfg-resumen-texto]');
        if (texto.textContent !== mensaje) texto.textContent = mensaje;
    }

    // ── Prefijos: el ejemplo sigue lo tipeado (el servidor guarda en mayúsculas y vacío = original) ──
    function ejemplificar(campo) {
        var salida = document.getElementById(campo.id + '-ejemplo');
        if (!salida) return;
        var prefijo = campo.value.trim().toUpperCase() || campo.dataset.defecto;
        salida.textContent = prefijo + salida.dataset.sufijo;
        var original = document.querySelector('[data-cfg-original="' + campo.id + '"]');
        if (original) original.hidden = prefijo === campo.dataset.defecto;
    }

    $$('[data-cfg-original]').forEach(function (boton) {
        boton.addEventListener('click', function () {
            var campo = document.getElementById(boton.dataset.cfgOriginal);
            campo.value = campo.dataset.defecto;
            campo.focus();
            campo.dispatchEvent(new Event('input', { bubbles: true }));
            campo.dispatchEvent(new Event('change', { bubbles: true }));
        });
    });

    function refrescar() {
        resumirCliente();
        $$('[data-cfg-prefijo]').forEach(ejemplificar);
    }

    ['input', 'change', 'cfg:restablecido'].forEach(function (evento) { document.addEventListener(evento, refrescar); });
    refrescar();
})();
