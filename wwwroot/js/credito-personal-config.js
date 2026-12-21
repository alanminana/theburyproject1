/* Configuración → Créditos y mora (Crédito personal, Mora, Recálculo de puntajes). Solo presentación: valida el servidor.
   Lo común (cambios sin guardar, mensajes junto al campo) está en configuracion-general.js. */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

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
