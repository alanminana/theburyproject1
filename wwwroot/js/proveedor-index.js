/**
 * proveedor-index.js
 *
 * Listado de proveedores. La búsqueda en vivo es erp-listado.js (reemplaza #proveedores-resultados); acá queda lo propio:
 * el selector «Ordenar» y la fila entera como enlace a la ficha («Importar / Exportar» sigue el filtro con planillas-menu.js).
 */
(() => {
    // «Ordenar» es un solo selector con el campo y el sentido («razonsocial:desc»): los pasa a orderBy y orderDirection del
    // formulario de búsqueda y lo envía (vuelve a la primera página, con la búsqueda y el estado actuales).
    function initOrden() {
        document.addEventListener('change', event => {
            const select = event.target.closest('[data-proveedor-orden]');
            const form = document.getElementById('form-filtros');
            if (!select || !form) return;
            const [campo, sentido] = select.value.split(':');
            [['orderBy', campo], ['orderDirection', sentido]].forEach(([name, value]) => {
                let input = form.elements.namedItem(name);
                if (!input) {
                    input = document.createElement('input');
                    input.type = 'hidden';
                    input.name = name;
                    form.appendChild(input);
                }
                input.value = value || '';
            });
            if (form.requestSubmit) form.requestSubmit(); else form.submit();
        });
    }

    // Toda la fila abre la ficha; los links, botones y formularios de la fila conservan su propia acción. Delegado en el documento:
    // la tabla se reemplaza en cada búsqueda.
    function initRowNavigation() {
        document.addEventListener('click', event => {
            const row = event.target.closest('#proveedores-tbody tr[data-row-href]');
            if (!row || event.target.closest('a, button, summary, form, input, select, textarea, label, [popover]')) return;
            if (window.getSelection && String(window.getSelection())) return;
            window.location.assign(row.dataset.rowHref);
        });
    }

    function init() {
        const moduleApi = window.TheBury && window.TheBury.ProveedorModule;
        if (moduleApi && typeof moduleApi.initIndex === 'function') {
            moduleApi.initIndex();
        }

        initOrden();
        initRowNavigation();
        // «Importar / Exportar» toma el filtro nuevo con listado:resultados (planillas-menu.js).
        // Los avisos los retira initIndex (proveedor-module.js): solo el de éxito, nunca el error ni la advertencia.
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init, { once: true });
    } else {
        init();
    }
})();
