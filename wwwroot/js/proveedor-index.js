/**
 * proveedor-index.js
 *
 * Listado de proveedores. La búsqueda en vivo es erp-listado.js (reemplaza #proveedores-resultados); acá queda lo propio:
 * el selector «Ordenar», la fila entera como enlace a la ficha y el botón «Planillas» al día con lo que se ve.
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

    // La planilla trae lo mismo que se ve: al buscar sin recargar, su enlace toma el filtro de la dirección (como el Catálogo).
    function actualizarPlanillas() {
        const boton = document.querySelector('[data-planillas-boton][data-planillas-filtro]');
        if (!boton) return;
        const permitidos = boton.getAttribute('data-planillas-filtro').toLowerCase().split(' ');
        const destino = new URL(boton.href, window.location.href);
        const filtro = new URLSearchParams();
        new URLSearchParams(window.location.search).forEach((valor, clave) => {
            if (permitidos.includes(clave.toLowerCase()) && valor.trim() !== '') filtro.set(clave, valor.trim());
        });
        filtro.set('entidad', destino.searchParams.get('entidad'));
        boton.setAttribute('href', `${destino.pathname}?${filtro}`);
    }

    function init() {
        const moduleApi = window.TheBury && window.TheBury.ProveedorModule;
        if (moduleApi && typeof moduleApi.initIndex === 'function') {
            moduleApi.initIndex();
        }

        initOrden();
        initRowNavigation();
        document.addEventListener('listado:resultados', actualizarPlanillas);
        // Los avisos los retira initIndex (proveedor-module.js): solo el de éxito, nunca el error ni la advertencia.
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init, { once: true });
    } else {
        init();
    }
})();
