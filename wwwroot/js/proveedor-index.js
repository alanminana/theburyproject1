/**
 * proveedor-index.js
 *
 * Listado de proveedores. La búsqueda en vivo es erp-listado.js (reemplaza #proveedores-resultados); acá queda lo propio:
 * las cantidades de «Mostrar» y la fila entera como enlace a la ficha («Importar / Exportar» sigue el filtro con planillas-menu.js).
 * El orden lo cambia el encabezado «Proveedor» (un enlace).
 */
(() => {
    // «Mostrar» (Más filtros) dice cuántos activos e inactivos tiene la búsqueda: al buscar sin recargar, la región nueva trae
    // las cantidades (data-conteo-* de _ProveedoresResultados).
    function initConteos() {
        document.addEventListener('listado:resultados', () => {
            const region = document.getElementById('proveedores-resultados');
            if (!region) return;
            document.querySelectorAll('#proveedor-filtro-estado option[data-proveedor-conteo]').forEach(opcion => {
                const valor = region.getAttribute('data-conteo-' + opcion.getAttribute('data-proveedor-conteo'));
                if (valor === null) return;
                opcion.textContent = opcion.getAttribute('data-texto') + ' (' + Number(valor).toLocaleString('es-AR') + ')';
            });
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

        initConteos();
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
