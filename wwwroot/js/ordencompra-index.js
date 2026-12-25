/**
 * ordencompra-index.js  –  listado de órdenes de compra
 *
 * - Auto-dismiss del aviso de éxito; el error (#toast-error) queda a la vista.
 * La búsqueda en vivo es erp-listado.js y las confirmaciones de la fila son declarativas (data-confirm-message en la vista).
 */
(() => {
    // autoDismissToasts (shared-ui.js) descarta todos los avisos de la página, incluido el error: con un error a la
    // vista no se llama, para que la persona alcance a leer por qué falló la operación.
    if (!document.getElementById('toast-error')
        && window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
        window.TheBury.autoDismissToasts(4000);
    }
})();
