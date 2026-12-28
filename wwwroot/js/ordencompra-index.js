/**
 * ordencompra-index.js  –  listado de órdenes de compra
 *
 * - Auto-dismiss del aviso de éxito; el error (#toast-error) queda a la vista.
 * La búsqueda en vivo es erp-listado.js y las confirmaciones de la fila son declarativas (data-confirm-message en la vista).
 */
(() => {
    // El error queda hasta que se cierra: autoDismissToasts (shared-ui.js) solo cierra los avisos de éxito.
    if (window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
        window.TheBury.autoDismissToasts(4000);
    }
})();
