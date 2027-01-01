/**
 * proveedor-module.js
 *
 * Shared frontend module for Proveedor pages.
 * Keeps page-specific wrappers small while centralizing:
 * - delegated modal actions
 * - los plegables del drawer (qué tiene cada uno, y abrirlo si un error del servidor cae adentro)
 * - details AJAX loading
 */
(() => {
    window.TheBury = window.TheBury || {};

    if (window.TheBury.ProveedorModule) {
        return;
    }

    let eventsBound = false;

    const getCreateModalApi = () => typeof ProveedorCrearModal !== 'undefined' ? ProveedorCrearModal : null;
    const getEditModalApi = () => typeof ProveedorEditarModal !== 'undefined' ? ProveedorEditarModal : null;
    // Cantidades de stock (no son importes: los importes van con TheBury.formatCurrency).
    const formatCantidad = value => Number(value || 0).toLocaleString('es-AR', { maximumFractionDigits: 2 });

    function getUi() {
        return globalThis.TheBury;
    }

    function getModalApi(target) {
        if (target === 'create') return getCreateModalApi();
        if (target === 'edit') return getEditModalApi();
        return null;
    }

    function invokeModalAction(target, action, proveedorId) {
        const api = getModalApi(target);
        if (!api) return;

        if (action === 'open' && typeof api.open === 'function') {
            if (target === 'edit') {
                if (Number.isFinite(proveedorId) && proveedorId > 0) {
                    api.open(proveedorId);
                }
                return;
            }

            api.open();
            return;
        }

        if (action === 'close' && typeof api.close === 'function') {
            api.close();
            return;
        }

        if (action === 'submit' && typeof api.submit === 'function') {
            api.submit();
        }
    }

    // El error y la advertencia quedan hasta que se cierran: autoDismissToasts (shared-ui.js) solo cierra los de éxito.
    function initToastDismiss() {
        const ui = getUi();
        if (ui && typeof ui.autoDismissToasts === 'function') {
            ui.autoDismissToasts(4000);
        }
    }

    function bindModuleEvents() {
        if (eventsBound) {
            return;
        }

        eventsBound = true;

        document.addEventListener('click', event => {
            const modalTrigger = event.target.closest('[data-proveedor-modal-action]');
            if (modalTrigger) {
                event.preventDefault();
                // Desde el menú «Más» (fila o encabezado): el menú se cierra antes de abrir el drawer, que si no queda tapado.
                const menu = modalTrigger.closest('[popover]');
                if (menu && menu.matches(':popover-open')) menu.hidePopover();

                const action = modalTrigger.getAttribute('data-proveedor-modal-action');
                const target = modalTrigger.getAttribute('data-proveedor-modal');
                const proveedorId = Number(modalTrigger.getAttribute('data-proveedor-id'));

                invokeModalAction(target, action, proveedorId);
                return;
            }
        });

        // Lo que dice cada plegable cerrado se mantiene al día mientras se completa el formulario.
        const alCambiar = event => {
            const form = event.target.closest && event.target.closest('form');
            if (form && form.querySelector('details[data-prov-plegable]')) resumirPlegables(form);
        };
        document.addEventListener('input', alCambiar);
        document.addEventListener('change', alCambiar);
        // toggle no burbujea: se escucha en captura. Al cerrar un plegable, su resumen refleja lo elegido adentro.
        document.addEventListener('toggle', event => {
            const details = event.target;
            if (details.matches && details.matches('details[data-prov-plegable]')) resumirPlegables(details.closest('form'));
        }, true);
    }

    // ── Plegables del drawer (Dirección, Qué le compramos, Más datos y notas) ─────────
    const plural = (n, uno, varios) => `${n} ${n === 1 ? uno : varios}`;

    function resumirPlegables(form) {
        if (!form) return;
        const valor = name => {
            const el = form.elements.namedItem(name);
            return el && typeof el.value === 'string' ? el.value.trim() : '';
        };
        const marcadas = name => form.querySelectorAll(`input[type="checkbox"][name="${name}"]:checked`).length;
        const textos = {
            direccion: () => [valor('Direccion'), valor('Ciudad'), valor('Provincia'), valor('CodigoPostal') ? `CP ${valor('CodigoPostal')}` : '']
                .filter(Boolean).join(', '),
            compra: () => {
                const partes = [];
                const productos = form.querySelectorAll('.picker-hidden-inputs input').length;
                const categorias = marcadas('CategoriasSeleccionadas');
                const marcas = marcadas('MarcasSeleccionadas');
                if (productos) partes.push(plural(productos, 'producto', 'productos'));
                if (categorias) partes.push(plural(categorias, 'categoría', 'categorías'));
                if (marcas) partes.push(plural(marcas, 'marca', 'marcas'));
                return partes.join(' · ');
            },
            notas: () => [valor('NombreFantasia'), valor('Contacto'), valor('Aclaraciones') ? 'con aclaraciones' : ''].filter(Boolean).join(' · ')
        };
        form.querySelectorAll('details[data-prov-plegable]').forEach(details => {
            const resumen = details.querySelector('[data-prov-resumen]');
            const texto = textos[details.dataset.provPlegable];
            if (resumen && texto) resumen.textContent = texto() || 'Sin cargar';
        });
    }

    // Al abrir el drawer los plegables arrancan cerrados, cada uno diciendo qué tiene.
    function prepararPlegables(form) {
        if (!form) return;
        form.querySelectorAll('details[data-prov-plegable]').forEach(details => { details.open = false; });
        resumirPlegables(form);
    }

    // Un error del servidor en un campo de un plegable cerrado: se abre para que se vea junto al campo (formularioModal.mostrarCampos).
    function mostrarCampos(invalidos) {
        invalidos.forEach(input => {
            const details = input.closest('details');
            if (details) details.open = true;
        });
    }

    function getDetailsRoot() {
        return document.querySelector('[data-proveedor-details]');
    }

    function getProveedorId() {
        const root = getDetailsRoot();
        if (!root) {
            return null;
        }

        const proveedorId = Number(root.getAttribute('data-proveedor-id'));
        return Number.isFinite(proveedorId) ? proveedorId : null;
    }

    // El badge tiene un ícono fijo: solo se reemplaza el texto.
    function setBadge(badge, text) {
        const target = badge.querySelector('[data-productos-badge-text]') || badge;
        target.textContent = text;
    }

    const productosRoot = () => document.getElementById('prov-productos');
    const puedeEditarProductos = () => productosRoot()?.getAttribute('data-puede-editar-productos') === 'true';
    // D7: el costo solo con productos.update; sin el permiso el servidor ni lo manda y la columna no existe.
    const puedeVerCosto = () => productosRoot()?.getAttribute('data-puede-ver-costo') === 'true';

    function columnasProductos() {
        return 3 + (puedeVerCosto() ? 1 : 0) + (puedeEditarProductos() ? 1 : 0);
    }

    function setProductosMensaje(tbody, texto, clase) {
        const tr = document.createElement('tr');
        const td = document.createElement('td');
        td.colSpan = columnasProductos();
        td.className = `proveedor-productos__mensaje${clase ? ` ${clase}` : ''}`;
        td.textContent = texto;
        tr.appendChild(td);
        tbody.replaceChildren(tr);
    }

    // Una celda con su columna (data-col) y, si hace falta, el rótulo que solo se ve en la tarjeta del teléfono (erp-listado.css).
    function celda(texto, clase, col, rotulo) {
        const td = document.createElement('td');
        if (clase) td.className = clase;
        if (col) td.dataset.col = col;
        if (rotulo) {
            const span = document.createElement('span');
            span.className = 'erp-listado__solo-tarjeta';
            span.textContent = `${rotulo} `;
            td.appendChild(span);
        }
        td.appendChild(document.createTextNode(texto));
        return td;
    }

    function renderProductos(data, tbody, badge) {
        tbody.replaceChildren();
        const puedeEditar = puedeEditarProductos();
        const verCosto = puedeVerCosto();
        const ui = getUi();

        data.forEach(producto => {
            const tr = document.createElement('tr');

            // Producto: el nombre y, debajo, el código y la categoría (no abre nada: negrita, sin el enlace de toda la fila).
            const tdProducto = document.createElement('td');
            tdProducto.dataset.col = 'numero';
            const nombre = document.createElement('span');
            nombre.className = 'erp-listado__cliente proveedor-productos__nombre';
            nombre.textContent = producto.nombre;
            tdProducto.appendChild(nombre);
            const dato = [producto.codigo ? `Código ${producto.codigo}` : '', producto.categoria || ''].filter(Boolean).join(' · ');
            if (dato) {
                const detalle = document.createElement('span');
                detalle.className = 'erp-listado__dato';
                detalle.textContent = dato;
                tdProducto.appendChild(detalle);
            }
            tr.appendChild(tdProducto);
            tr.appendChild(celda(producto.marca || 'Sin marca', '', 'marca', 'Marca'));
            tr.appendChild(celda(formatCantidad(producto.stock), 'erp-tabla__num', 'stock', 'Stock'));

            if (verCosto) {
                // Costo 0 = «Sin costo» (D-15): no es un precio de compra de $0.
                const costo = Number(producto.precio);
                tr.appendChild(celda(costo > 0 && ui && typeof ui.formatCurrency === 'function' ? ui.formatCurrency(costo) : 'Sin costo', 'erp-tabla__num', 'total', 'Costo'));
            }

            if (puedeEditar) {
                // Abre el modal de edición del Catálogo con este producto ya cargado.
                const tdAcciones = document.createElement('td');
                tdAcciones.className = 'erp-listado__acciones';
                const link = document.createElement('a');
                link.href = `/Catalogo?searchTerm=${encodeURIComponent(producto.codigo || producto.nombre)}&editarProducto=${encodeURIComponent(producto.id)}`;
                link.className = 'btn-erp-secondary btn-erp-sm no-underline';
                link.setAttribute('aria-label', `Editar producto ${producto.nombre}`);
                link.textContent = 'Editar';
                tdAcciones.appendChild(link);
                tr.appendChild(tdAcciones);
            }

            tbody.appendChild(tr);
        });

        setBadge(badge, plural(data.length, 'producto', 'productos'));
    }

    async function loadProductos() {
        const proveedorId = getProveedorId();
        const tbody = document.getElementById('productos-tbody');
        const badge = document.getElementById('productos-badge');

        if (!proveedorId || !tbody || !badge) {
            return;
        }

        setProductosMensaje(tbody, 'Cargando productos…');

        try {
            const response = await fetch(`/Proveedor/GetProductos/${proveedorId}`);
            // Un 500 no es "sin productos": tiene que verse como error, no como lista vacía.
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            const data = await response.json();

            if (!Array.isArray(data) || !data.length) {
                setProductosMensaje(tbody, 'No hay productos asociados a este proveedor.');
                setBadge(badge, 'Sin productos');
            } else {
                renderProductos(data, tbody, badge);
            }
        } catch {
            setProductosMensaje(tbody, 'No se pudieron cargar los productos. Recargá la página para reintentar.', 'proveedor-productos__mensaje--error');
            setBadge(badge, 'Error');
        }
    }

    function initIndex() {
        bindModuleEvents();
        initToastDismiss();
        if (typeof ProveedorProductPicker !== 'undefined') {
            ProveedorProductPicker.init();
        }
    }

    function initDetails() {
        bindModuleEvents();
        initToastDismiss();
        // El drawer de edición de Details necesita el picker: sin él no carga los productos del proveedor
        // y al guardar se borrarían.
        if (typeof ProveedorProductPicker !== 'undefined') {
            ProveedorProductPicker.init();
        }
        loadProductos();
    }

    window.TheBury.ProveedorModule = {
        initIndex,
        initDetails,
        prepararPlegables,
        resumirPlegables,
        mostrarCampos
    };
})();
