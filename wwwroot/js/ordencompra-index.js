/**
 * ordencompra-index.js  –  Órdenes de Compra Index page
 *
 * - Auto-dismiss del aviso de éxito; el error (#toast-error) queda a la vista
 * - Initialize the module scroll affordance
 * La confirmación de "avanzar envío" es declarativa (data-confirm-message en la vista).
 */
(() => {
    // autoDismissToasts (shared-ui.js) descarta todos los avisos de la página, incluido el error: con un error a la
    // vista no se llama, para que la persona alcance a leer por qué falló la operación.
    if (!document.getElementById('toast-error')
        && window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
        window.TheBury.autoDismissToasts(4000);
    }

    if (window.TheBury && typeof window.TheBury.initHorizontalScrollAffordance === 'function') {
        window.TheBury.initHorizontalScrollAffordance(document.querySelector('[data-oc-scroll]'));
    }
})();
