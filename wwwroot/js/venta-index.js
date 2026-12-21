/**
 * venta-index.js — listado de ventas: explica por qué «Nueva venta» está bloqueada. La búsqueda es erp-listado.js.
 */
(() => {
    'use strict';

    window.VentaModule?.initSharedUi?.();

    document.querySelectorAll('[data-action="nueva-venta-bloqueada"]').forEach((boton) => {
        boton.addEventListener('click', () => {
            const aviso = document.getElementById('panel-caja-cerrada');
            if (!aviso) return;
            aviso.scrollIntoView({ block: 'center' });
            (aviso.querySelector('a') || aviso).focus({ preventScroll: true });
        });
    });
})();
