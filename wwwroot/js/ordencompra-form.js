/**
 * ordencompra-form.js - Create / Edit Orden de Compra
 *
 * - Product search dropdown from embedded JSON data
 * - Add / remove product rows
 * - Live totals calculation (subtotal, descuento, iva, total)
 * - Generates hidden inputs for model binding: Detalles[i].PropertyName
 * - Nada cambia solo (rediseño de Proveedores, tanda 1): un producto repetido suma su cantidad con el precio de su línea y lo
 *   dice (P-16); el descuento mayor que el subtotal y la fecha de emisión fuera de rango se avisan junto al campo (P-19, P-18);
 *   salir con productos cargados pregunta antes (P-05); las advertencias quedan hasta cerrarlas (Catálogo A-2).
 */
(() => {
    const form = document.getElementById('form-orden');
    if (!form) return;

    const tbody = document.getElementById('tabla-productos');
    const inpBuscar = document.getElementById('inp-buscar-producto');
    const dropdown = document.getElementById('dropdown-productos');
    const inpCantidad = document.getElementById('inp-cantidad');
    const inpPrecio = document.getElementById('inp-precio');
    const btnAgregar = document.getElementById('btn-agregar');
    const inpDescuento = document.getElementById('inp-descuento');
    const avisoDescuento = document.getElementById('oc-descuento-aviso');
    const inpFechaEmision = document.getElementById('FechaEmision');
    const errorFechaEmision = document.getElementById('FechaEmision-error');
    // Un <select>, o un campo oculto cuando el proveedor viene fijo desde su ficha (no se elige ni se filtra).
    const selectProveedor = document.getElementById('ProveedorId');
    const proveedorElegible = selectProveedor instanceof HTMLSelectElement;

    const lblSubtotal = document.getElementById('lbl-subtotal');
    const lblDescuento = document.getElementById('lbl-descuento');
    const lblIva = document.getElementById('lbl-iva');
    const lblTotal = document.getElementById('lbl-total');
    const lblProductos = document.getElementById('lbl-productos');
    const proveedorInfo = document.getElementById('ordencompra-proveedor-info');
    const resultadosEstado = document.getElementById('ordencompra-resultados-estado');

    const hdnSubtotal = document.getElementById('hdn-subtotal');
    const hdnDescuento = document.getElementById('hdn-descuento');
    const hdnIva = document.getElementById('hdn-iva');
    const hdnTotal = document.getElementById('hdn-total');

    const feedback = document.getElementById('ordencompra-feedback');
    const feedbackTitle = document.querySelector('[data-feedback-title]');
    const feedbackMessage = document.querySelector('[data-feedback-message]');
    const feedbackIcon = document.querySelector('[data-feedback-icon]');
    const feedbackLink = document.querySelector('[data-feedback-link]');
    const feedbackClose = document.querySelector('[data-feedback-close]');

    const normalizeText = (window.TheBury && typeof window.TheBury.normalizeText === 'function')
        ? window.TheBury.normalizeText
        : (value) => (value || '').toString().toLowerCase();

    const productos = readJsonData('ordencompra-productos-data', window.__productosDisponibles || [])
        .map(mapProducto)
        .filter(p => p.id > 0);

    const proveedores = readJsonData('ordencompra-proveedores-data', [])
        .map(mapProveedor)
        .filter(p => p.id > 0);

    let filas = readJsonData('ordencompra-detalles-data', [])
        .map(mapDetalle)
        .filter(f => f.productoId > 0 && f.cantidad > 0);

    let productoSeleccionado = null;
    let feedbackTimer = null;

    // Lo que lleva un enlace que abre otra pestaña: el ícono y, para el lector de pantalla, el aviso.
    const PESTANA_NUEVA = '<span class="sr-only"> (se abre en otra pestaña)</span><span class="material-symbols-outlined oc-pestana-nueva" aria-hidden="true">open_in_new</span>';

    function readJsonData(id, fallback) {
        const node = document.getElementById(id);
        if (!node || !node.textContent) return fallback;

        try {
            return JSON.parse(node.textContent);
        } catch (error) {
            console.warn(`No se pudo parsear ${id}`, error);
            return fallback;
        }
    }

    function mapProducto(producto) {
        return {
            id: parseInt(producto?.id ?? producto?.Id ?? 0, 10) || 0,
            nombre: `${producto?.nombre ?? producto?.Nombre ?? ''}`,
            codigo: `${producto?.codigo ?? producto?.Codigo ?? ''}`,
            precioCompra: parseFloat(producto?.precioCompra ?? producto?.PrecioCompra ?? 0) || 0,
            porcentajeIva: parseFloat(producto?.porcentajeIva ?? producto?.PorcentajeIva ?? 0) || 0
        };
    }

    function porcentajeIvaDeProducto(productoId) {
        const producto = productos.find(p => p.id === productoId);
        return producto ? producto.porcentajeIva : 0;
    }

    function mapProveedor(proveedor) {
        const productoIds = proveedor?.productoIds ?? proveedor?.ProductoIds ?? [];

        return {
            id: parseInt(proveedor?.id ?? proveedor?.Id ?? 0, 10) || 0,
            nombre: `${proveedor?.nombre ?? proveedor?.Nombre ?? ''}`,
            productoIds: Array.isArray(productoIds)
                ? productoIds.map(id => parseInt(id, 10) || 0).filter(id => id > 0)
                : []
        };
    }

    function mapDetalle(detalle) {
        const cantidad = parseInt(detalle?.cantidad ?? detalle?.Cantidad ?? 0, 10) || 0;
        const precio = parseFloat(detalle?.precioUnitario ?? detalle?.PrecioUnitario ?? 0) || 0;
        const subtotal = parseFloat(detalle?.subtotal ?? detalle?.Subtotal ?? 0) || (cantidad * precio);
        const productoId = parseInt(detalle?.productoId ?? detalle?.ProductoId ?? 0, 10) || 0;

        return {
            id: parseInt(detalle?.id ?? detalle?.Id ?? 0, 10) || 0,
            productoId,
            nombre: `${detalle?.productoNombre ?? detalle?.ProductoNombre ?? ''}`,
            codigo: `${detalle?.productoCodigo ?? detalle?.ProductoCodigo ?? ''}`,
            cantidad,
            precio,
            subtotal,
            porcentajeIva: porcentajeIvaDeProducto(productoId)
        };
    }

    // Se usa también dentro de atributos: tiene que escapar comillas.
    function esc(value) {
        return window.TheBury.escapeHtml(value);
    }

    function num(value) {
        return parseFloat(value || 0).toFixed(2);
    }

    // Importes para mostrar ($ 1.234,56, el formato de todo el sistema): solo texto en pantalla, nunca se envían.
    function money(value) {
        return window.TheBury.formatCurrency(parseFloat(value) || 0);
    }

    // Unidades con separador de miles (1.200).
    function unidadesTexto(cantidad) {
        return cantidad.toLocaleString('es-AR');
    }

    // Formato de los campos hidden que viajan al servidor (Detalles[i].PrecioUnitario/Subtotal, Subtotal, Descuento,
    // Iva, Total): dos decimales con COMA y sin separador de miles ("1234,56"). El servidor los lee con
    // DecimalModelBinder, que acepta coma o punto sin depender de la cultura (verificado: "1234,56" se guarda 1234.56).
    // Los inputs visibles type="number" (Precio, Descuento) sí trabajan con punto, porque así los entrega el navegador;
    // solo alimentan el cálculo y no se envían (no tienen name).
    function numForPost(value) {
        return num(value).replace('.', ',');
    }

    function getProveedorIdSeleccionado() {
        return parseInt(selectProveedor?.value || '0', 10) || 0;
    }

    function getProveedorSeleccionado() {
        const proveedorId = getProveedorIdSeleccionado();
        return proveedores.find(proveedor => proveedor.id === proveedorId) || null;
    }

    function proveedorPermiteProducto(productoId) {
        const proveedor = getProveedorSeleccionado();
        if (!proveedor || !proveedor.productoIds.length) return true;

        return proveedor.productoIds.includes(productoId);
    }

    function getProductosDisponibles() {
        const proveedor = getProveedorSeleccionado();
        if (!proveedor || !proveedor.productoIds.length) return productos;

        const productoIdsPermitidos = new Set(proveedor.productoIds);
        return productos.filter(producto => productoIdsPermitidos.has(producto.id));
    }

    function renderProveedorOptions(proveedoresPermitidos, selectedValue) {
        if (!proveedorElegible || !proveedores.length) return;

        const selected = selectedValue != null ? `${selectedValue || ''}` : selectProveedor.value;
        const permitidos = proveedoresPermitidos instanceof Set ? proveedoresPermitidos : null;
        const options = ['<option value="">Elegí un proveedor</option>'];

        proveedores.forEach((proveedor) => {
            if (permitidos && !permitidos.has(proveedor.id)) return;
            options.push(`<option value="${proveedor.id}">${esc(proveedor.nombre)}</option>`);
        });

        selectProveedor.innerHTML = options.join('');

        if (selected && Array.from(selectProveedor.options).some(option => option.value === selected)) {
            selectProveedor.value = selected;
        } else {
            selectProveedor.value = '';
        }
    }

    function getProductoIdsParaFiltrarProveedores() {
        if (productoSeleccionado?.id > 0) return [productoSeleccionado.id];

        return Array.from(new Set(
            filas
                .map(fila => fila.productoId)
                .filter(productoId => productoId > 0)
        ));
    }

    let sinProveedorParaProducto = false;

    function actualizarProveedoresPorProductoContexto() {
        sinProveedorParaProducto = false;
        btnAgregar?.removeAttribute('aria-disabled');
        if (!proveedorElegible || !proveedores.length) return;

        const proveedorId = getProveedorIdSeleccionado();
        if (proveedorId > 0) {
            renderProveedorOptions(null, proveedorId);
            return;
        }

        const productoIds = getProductoIdsParaFiltrarProveedores();
        if (!productoIds.length) {
            renderProveedorOptions(null, '');
            return;
        }

        const proveedoresPermitidos = new Set(
            proveedores
                .filter(proveedor => productoIds.every(productoId => proveedor.productoIds.includes(productoId)))
                .map(proveedor => proveedor.id)
        );

        renderProveedorOptions(proveedoresPermitidos, '');
        btnAgregar?.removeAttribute('aria-disabled');

        if (!proveedoresPermitidos.size) {
            sinProveedorParaProducto = true;
            if (btnAgregar) btnAgregar.setAttribute('aria-disabled', 'true');
            showFeedback('Ningún proveedor tiene este producto asociado. Asocialo desde Proveedores → Editar, o elegí otro producto.', {
                variant: 'warning',
                title: 'Sin proveedores asociados',
                sticky: true,
                href: '/Proveedor',
                hrefLabel: 'Ir a Proveedores',
                // Se abre en otra pestaña: la orden que se está armando no se pierde (P-05).
                pestanaNueva: true
            });
        }
    }

    function limpiarProductoSeleccionado() {
        productoSeleccionado = null;
        if (inpBuscar) inpBuscar.value = '';
        if (inpPrecio) inpPrecio.value = '';
        setDropdownVisible(false);
    }

    function getProductosNoPermitidosPorProveedor() {
        const proveedor = getProveedorSeleccionado();
        if (!proveedor || !proveedor.productoIds.length) return [];

        return filas.filter(fila => !proveedor.productoIds.includes(fila.productoId));
    }

    // Contexto del proveedor elegido: cuántos productos ofrece el buscador (el servidor es quien valida).
    function actualizarInfoProveedor() {
        if (!proveedorInfo) return;
        const proveedor = getProveedorSeleccionado();
        if (!proveedor) {
            proveedorInfo.textContent = '';
            return;
        }

        const cantidad = getProductosDisponibles().length;
        proveedorInfo.textContent = proveedor.productoIds.length
            ? `El buscador ofrece ${cantidad} producto${cantidad === 1 ? '' : 's'} asociado${cantidad === 1 ? '' : 's'} a este proveedor.`
            : 'Este proveedor no tiene productos asociados: el buscador ofrece todo el catálogo.';
    }

    // Flechas sobre el buscador: la opción activa se anuncia con aria-activedescendant sin sacar el foco del campo.
    function opciones() {
        return Array.from(dropdown?.querySelectorAll('[role="option"]') || []);
    }

    function activarOpcion(indice) {
        const items = opciones();
        items.forEach((item, i) => item.setAttribute('aria-selected', i === indice ? 'true' : 'false'));
        const activa = items[indice];
        if (activa) {
            inpBuscar?.setAttribute('aria-activedescendant', activa.id);
            activa.scrollIntoView({ block: 'nearest' });
        } else {
            inpBuscar?.removeAttribute('aria-activedescendant');
        }
    }

    function indiceActivo() {
        return opciones().findIndex(item => item.getAttribute('aria-selected') === 'true');
    }

    function setDropdownVisible(visible) {
        if (!dropdown) return;
        dropdown.classList.toggle('hidden', !visible);
        if (inpBuscar) {
            inpBuscar.setAttribute('aria-expanded', visible ? 'true' : 'false');
            if (!visible) inpBuscar.removeAttribute('aria-activedescendant');
        }
    }

    function renderDropdown(results, noAsociados) {
        if (!dropdown) return;

        const sinAsociar = noAsociados || [];

        if (!results.length && !sinAsociar.length) {
            dropdown.innerHTML = '';
            setDropdownVisible(false);
            return;
        }

        const items = results.map((producto) => `
            <button type="button"
                    role="option"
                    id="oc-opcion-${producto.id}"
                    aria-selected="false"
                    tabindex="-1"
                    class="oc-option w-full px-4 py-3 text-left hover:bg-slate-100 dark:hover:bg-slate-700 flex justify-between items-center gap-4 transition-colors"
                    data-id="${producto.id}"
                    data-nombre="${esc(producto.nombre)}"
                    data-codigo="${esc(producto.codigo)}"
                    data-precio="${producto.precioCompra}"
                    data-porcentaje-iva="${producto.porcentajeIva}">
                <span class="min-w-0">
                    <span class="oc-option__nombre" title="${esc(producto.nombre)}">${esc(producto.nombre)}</span>
                    <span class="oc-option__dato">${esc(producto.codigo)}</span>
                </span>
                <span class="oc-option__precio">${money(producto.precioCompra)}</span>
            </button>
        `).join('');

        let aviso = '';
        if (sinAsociar.length) {
            const proveedor = getProveedorSeleccionado();
            const nombreProveedor = proveedor ? esc(proveedor.nombre) : 'el proveedor elegido';
            const lista = sinAsociar.slice(0, 3).map(p => esc(`${p.nombre} (${p.codigo})`)).join(', ');
            const resto = sinAsociar.length > 3 ? ` y ${sinAsociar.length - 3} más` : '';
            // P-05: el enlace abre de verdad en otra pestaña (como dice su ícono), así la orden que se está armando no se pierde.
            aviso = `
            <div class="oc-dropdown__aviso" role="note">
                <p class="oc-dropdown__aviso-titulo">${results.length ? 'Otros productos coinciden' : 'Hay productos que coinciden'}, pero no están asociados a ${nombreProveedor}:</p>
                <p class="oc-dropdown__aviso-lista">${lista}${resto}.</p>
                <a href="/Proveedor/Details/${getProveedorIdSeleccionado()}" target="_blank" rel="noopener" class="oc-dropdown__aviso-enlace" data-oc-pestana-nueva>
                    Asociarlos desde el proveedor${PESTANA_NUEVA}
                </a>
            </div>`;
        }

        // El listbox contiene solo opciones: el aviso (con enlace) queda fuera de él.
        const lista = results.length
            ? `<div id="oc-lista-productos" role="listbox" aria-label="Productos encontrados">${items}</div>`
            : '';
        dropdown.innerHTML = lista + aviso;
        inpBuscar?.setAttribute('aria-controls', results.length ? 'oc-lista-productos' : 'dropdown-productos');
        if (resultadosEstado) {
            resultadosEstado.textContent = results.length
                ? `${results.length} resultado${results.length === 1 ? '' : 's'}. Usá las flechas para elegir.`
                : 'Sin resultados disponibles.';
        }

        setDropdownVisible(true);

        // En pantallas chicas el buscador queda al borde: el aviso tiene que verse sin scrollear a mano.
        if (aviso) dropdown.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
    }

    function hideFeedback() {
        if (!feedback) return;
        feedback.hidden = true;
        feedback.dataset.variant = '';
        if (feedbackLink) feedbackLink.hidden = true;

        if (feedbackTimer) {
            clearTimeout(feedbackTimer);
            feedbackTimer = null;
        }
    }

    function showFeedback(message, options) {
        if (!feedback || !feedbackTitle || !feedbackMessage || !feedbackIcon) return;

        const variant = options?.variant || 'warning';
        const title = options?.title || 'Revisá este paso';
        const icons = {
            error: 'error',
            warning: 'warning',
            success: 'check_circle'
        };

        if (feedbackTimer) {
            clearTimeout(feedbackTimer);
        }

        feedback.dataset.variant = variant;
        // La variante también como clase canónica (alert-erp-*; el color lo sigue dando ordencompra-module.css): así
        // TheBury.esAvisoPersistente reconoce la advertencia y el error, igual que en el resto del ERP.
        Object.keys(icons).forEach((v) => feedback.classList.toggle(`alert-erp-${v}`, v === variant));
        feedbackTitle.textContent = title;
        feedbackMessage.textContent = message;
        feedbackIcon.textContent = icons[variant] || 'info';
        if (feedbackLink) {
            // Acción opcional del aviso: lleva a resolver el bloqueo en vez de solo describirlo.
            feedbackLink.hidden = !options?.href;
            if (options?.href) {
                feedbackLink.href = options.href;
                feedbackLink.textContent = options.hrefLabel || 'Ver más';
                if (options.pestanaNueva) {
                    feedbackLink.target = '_blank';
                    feedbackLink.rel = 'noopener';
                    feedbackLink.insertAdjacentHTML('beforeend', PESTANA_NUEVA);
                } else {
                    feedbackLink.removeAttribute('target');
                    feedbackLink.removeAttribute('rel');
                }
            }
        }
        feedback.hidden = false;

        const rect = feedback.getBoundingClientRect();
        const outOfView = rect.top < 0 || rect.bottom > window.innerHeight;
        if (outOfView) {
            feedback.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }

        // Catálogo A-2: los errores y las advertencias no se borran solos; quedan hasta que la persona los cierra («Cerrar
        // mensaje») o hasta que cambia lo que explican (hideFeedback). Solo el aviso de éxito se retira solo.
        // "sticky": tampoco se retira solo aunque sea de éxito.
        const persistente = typeof window.TheBury?.esAvisoPersistente === 'function'
            ? window.TheBury.esAvisoPersistente(feedback)
            : variant !== 'success';
        if (persistente || options?.sticky) return;

        feedbackTimer = window.setTimeout(hideFeedback, 3200);
    }

    function seleccionarProductoDesdeElemento(item) {
        productoSeleccionado = {
            id: parseInt(item.dataset.id, 10),
            nombre: item.dataset.nombre || '',
            codigo: item.dataset.codigo || '',
            precio: parseFloat(item.dataset.precio) || 0,
            porcentajeIva: parseFloat(item.dataset.porcentajeIva) || 0
        };

        if (inpBuscar) inpBuscar.value = productoSeleccionado.nombre;
        if (inpPrecio) inpPrecio.value = productoSeleccionado.precio.toFixed(2);

        hideFeedback();
        setDropdownVisible(false);
        actualizarProveedoresPorProductoContexto();

        // Teclado: elegir el producto lleva directo a Cantidad.
        if (inpCantidad) {
            inpCantidad.focus();
            inpCantidad.select();
        }
    }

    function agregarProducto() {
        if (!productoSeleccionado) {
            const escrito = (inpBuscar?.value || '').trim();
            showFeedback(escrito
                ? `"${escrito}" todavía no es un producto elegido. Seleccionalo de la lista que aparece al escribir; si no aparece ninguno, no está asociado al proveedor.`
                : 'Seleccioná un producto desde el buscador antes de agregarlo.', {
                variant: 'warning',
                title: 'Falta elegir un producto'
            });
            inpBuscar?.focus();
            return;
        }

        if (sinProveedorParaProducto) {
            inpBuscar?.focus();
            return;
        }

        if (!proveedorPermiteProducto(productoSeleccionado.id)) {
            showFeedback('El producto seleccionado no está asociado al proveedor elegido.', {
                variant: 'error',
                title: 'Producto no asociado'
            });
            limpiarProductoSeleccionado();
            inpBuscar?.focus();
            return;
        }

        const cantidad = Number(inpCantidad?.value || '0');
        const precio = parseFloat(inpPrecio?.value || '0') || 0;

        if (cantidad <= 0) {
            showFeedback('La cantidad debe ser mayor a 0.', {
                variant: 'error',
                title: 'Cantidad inválida'
            });
            inpCantidad?.focus();
            return;
        }

        if (!Number.isInteger(cantidad)) {
            showFeedback('Ingresá una cantidad entera mayor que cero.', {
                variant: 'error',
                title: 'Cantidad inválida'
            });
            inpCantidad?.focus();
            return;
        }

        if (precio <= 0) {
            showFeedback('El precio debe ser mayor a 0.', {
                variant: 'error',
                title: 'Precio inválido'
            });
            inpPrecio?.focus();
            return;
        }

        const existente = filas.find(fila => fila.productoId === productoSeleccionado.id);

        if (existente) {
            // P-16: un producto repetido suma la cantidad a su línea y conserva el precio de esa línea; nunca lo pisa en silencio.
            // Las líneas todavía no se editan: si el precio cambió, se quita la línea y se vuelve a agregar.
            const antes = existente.cantidad;
            existente.cantidad += cantidad;
            existente.subtotal = existente.cantidad * existente.precio;
            existente.porcentajeIva = productoSeleccionado.porcentajeIva;

            const unidades = `${unidadesTexto(existente.cantidad)} unidad${existente.cantidad === 1 ? '' : 'es'}`;
            const suma = `se sumaron las cantidades (${unidadesTexto(antes)} + ${unidadesTexto(cantidad)}) y ahora son ${unidades} a ${money(existente.precio)}`;
            const mismoPrecio = num(existente.precio) === num(precio);
            showFeedback(mismoPrecio
                ? `«${existente.nombre}» ya estaba en la orden: ${suma}.`
                : `«${existente.nombre}» ya estaba en la orden a ${money(existente.precio)}: ${suma}. No se usó el precio que escribiste (${money(precio)}). Si el precio cambió, tocá «Quitar» en esa fila y volvé a agregar las ${unidades} con el precio nuevo.`, {
                variant: mismoPrecio ? 'success' : 'warning',
                title: mismoPrecio ? 'Producto repetido: se sumó a su línea' : 'Producto repetido: se mantuvo el precio de su línea'
            });
        } else {
            filas.push({
                productoId: productoSeleccionado.id,
                nombre: productoSeleccionado.nombre,
                codigo: productoSeleccionado.codigo,
                cantidad,
                precio,
                subtotal: cantidad * precio,
                porcentajeIva: productoSeleccionado.porcentajeIva
            });

            hideFeedback();
        }

        const productoId = productoSeleccionado.id;
        productoSeleccionado = null;

        if (inpBuscar) {
            inpBuscar.value = '';
            if (!existente) inpBuscar.focus();
        }

        if (inpCantidad) inpCantidad.value = '1';
        if (inpPrecio) inpPrecio.value = '';

        renderTabla();
        calcularTotales({ revisarDescuento: true });
        actualizarProveedoresPorProductoContexto();

        // El foco va a la línea que cambió, para ver el resultado (y, con Tab, su «Quitar»).
        if (existente) {
            const fila = tbody?.querySelector(`tr[data-producto-id="${productoId}"]`);
            if (fila) {
                fila.tabIndex = -1;
                fila.dataset.ocRepetida = '';
                fila.focus();
            }
        }
    }

    function crearEmptyState() {
        const tr = document.createElement('tr');
        tr.id = 'empty-state';
        tr.innerHTML = `
            <td colspan="5" class="oc-alta__vacio">
                <p class="erp-vacio__titulo">Todavía no agregaste productos</p>
                <p>Buscalos por nombre o código en el campo de arriba.</p>
            </td>
        `;
        return tr;
    }

    function renderTabla() {
        if (!tbody) return;

        tbody.innerHTML = '';

        if (lblProductos) {
            const unidades = filas.reduce((sum, fila) => sum + fila.cantidad, 0);
            lblProductos.textContent = filas.length
                ? `${filas.length} · ${unidadesTexto(unidades)} unidad${unidades === 1 ? '' : 'es'}`
                : 'Sin productos';
        }

        if (!filas.length) {
            tbody.appendChild(crearEmptyState());
            return;
        }

        filas.forEach((fila, index) => {
            const tr = document.createElement('tr');
            tr.dataset.productoId = String(fila.productoId);
            // La fila de la tabla de Clientes (erp-listado.css): el producto en erp-listado__cliente (la fila no abre nada), el subtotal
            // en erp-listado__total y, en la tarjeta del teléfono, el rótulo de cada número (erp-listado__solo-tarjeta).
            tr.innerHTML = `
                <td data-col="producto">
                    <span class="erp-listado__cliente">${esc(fila.nombre)}</span>
                    <span class="erp-listado__dato">${esc(fila.codigo)}</span>
                    <input type="hidden" name="Detalles[${index}].Id" value="${fila.id || 0}" />
                    <input type="hidden" name="Detalles[${index}].ProductoId" value="${fila.productoId}" />
                    <input type="hidden" name="Detalles[${index}].ProductoNombre" value="${esc(fila.nombre)}" />
                    <input type="hidden" name="Detalles[${index}].ProductoCodigo" value="${esc(fila.codigo)}" />
                    <input type="hidden" name="Detalles[${index}].Cantidad" value="${fila.cantidad}" />
                    <input type="hidden" name="Detalles[${index}].PrecioUnitario" value="${numForPost(fila.precio)}" />
                    <input type="hidden" name="Detalles[${index}].Subtotal" value="${numForPost(fila.subtotal)}" />
                </td>
                <td data-col="cantidad" class="erp-tabla__num"><span class="erp-listado__solo-tarjeta">Cantidad </span>${unidadesTexto(fila.cantidad)}</td>
                <td data-col="precio" class="erp-tabla__num"><span class="erp-listado__solo-tarjeta">Precio </span>${money(fila.precio)}</td>
                <td data-col="total" class="erp-tabla__num"><span class="erp-listado__total">${money(fila.subtotal)}</span></td>
                <td class="erp-listado__acciones">
                    <button type="button" data-remove="${index}" aria-label="Quitar ${esc(fila.nombre)}" class="btn-erp-ghost btn-erp-sm">
                        <span class="material-symbols-outlined" aria-hidden="true">delete</span>
                        Quitar
                    </button>
                </td>
            `;

            tbody.appendChild(tr);
        });
    }

    // Suma o quita un id de aria-describedby sin tocar los demás.
    function describir(input, id, agregar) {
        const ids = (input.getAttribute('aria-describedby') || '').split(/\s+/).filter(x => x && x !== id);
        if (agregar) ids.push(id);
        if (ids.length) {
            input.setAttribute('aria-describedby', ids.join(' '));
        } else {
            input.removeAttribute('aria-describedby');
        }
    }

    // P-19: un descuento mayor que el subtotal deja el total en $ 0 (el servidor lo acepta): se avisa junto al campo, sin cambiar
    // lo escrito. Mientras se escribe el aviso solo se actualiza o se quita; aparece al terminar de escribirlo o al cambiar los
    // productos (mostrar).
    function avisarDescuento(subtotal, descuento, mostrar) {
        if (!avisoDescuento || !inpDescuento) return;

        const escrito = parseFloat(inpDescuento.value || '0') || 0;
        let mensaje = '';
        if (escrito < 0) {
            mensaje = 'El descuento no puede ser negativo: escribí el importe sin el signo menos.';
        } else if (filas.length && descuento > subtotal) {
            mensaje = `El descuento (${money(descuento)}) es mayor que el subtotal (${money(subtotal)}): así el total queda en ${money(0)}. Revisá el importe.`;
        }

        const aLaVista = avisoDescuento.textContent !== '';
        if (!mensaje) {
            if (aLaVista) {
                avisoDescuento.textContent = '';
                describir(inpDescuento, avisoDescuento.id, false);
            }
            return;
        }

        if (!mostrar && !aLaVista) return;
        if (avisoDescuento.textContent !== mensaje) avisoDescuento.textContent = mensaje;
        describir(inpDescuento, avisoDescuento.id, true);
        // El campo vive en un plegable: si está cerrado, el aviso no se vería.
        const plegable = inpDescuento.closest('details');
        if (plegable && !plegable.open) plegable.open = true;
    }

    // Los precios unitarios ya incluyen IVA: el total es subtotal - descuento y el IVA
    // solo se desglosa por línea (alícuota del producto), nunca se suma al total.
    // Vista previa: el cálculo autoritativo lo hace el backend al guardar.
    // options.revisarDescuento: el subtotal cambió por algo que no es el descuento (o se terminó de escribir): el aviso se muestra.
    function calcularTotales(options = {}) {
        const subtotal = filas.reduce((sum, fila) => sum + fila.subtotal, 0);
        const descuento = Math.max(0, parseFloat(inpDescuento?.value || '0') || 0);
        const total = Math.max(0, subtotal - descuento);
        avisarDescuento(subtotal, descuento, options.revisarDescuento);
        const factorDescuento = subtotal > 0 ? total / subtotal : 0;
        const iva = filas.reduce((sum, fila) => {
            const pct = fila.porcentajeIva || 0;
            if (pct <= 0) return sum;
            const base = fila.subtotal * factorDescuento;
            return sum + (base - base / (1 + pct / 100));
        }, 0);

        if (lblSubtotal) lblSubtotal.textContent = money(subtotal);
        if (lblDescuento) lblDescuento.textContent = `- ${money(descuento)}`;
        if (lblIva) lblIva.textContent = money(iva);
        if (lblTotal) lblTotal.textContent = money(total);

        if (hdnSubtotal) hdnSubtotal.value = numForPost(subtotal);
        if (hdnDescuento) hdnDescuento.value = numForPost(descuento);
        if (hdnIva) hdnIva.value = numForPost(iva);
        if (hdnTotal) hdnTotal.value = numForPost(total);

        // Cada cambio de productos o importes pasa por acá: decide si salir de la pantalla pregunta antes (P-05).
        vigilarSalida();
    }

    document.querySelectorAll('[data-dismiss-target]').forEach((button) => {
        button.addEventListener('click', () => {
            const targetId = button.getAttribute('data-dismiss-target');
            if (!targetId) return;
            document.getElementById(targetId)?.remove();
        });
    });

    feedbackClose?.addEventListener('click', hideFeedback);

    selectProveedor?.addEventListener('change', () => {
        hideFeedback();

        if (productoSeleccionado && !proveedorPermiteProducto(productoSeleccionado.id)) {
            showFeedback('El producto seleccionado no está asociado al proveedor elegido.', {
                variant: 'warning',
                title: 'Producto no asociado'
            });
            limpiarProductoSeleccionado();
        }

        actualizarProveedoresPorProductoContexto();
        actualizarInfoProveedor();
        setDropdownVisible(false);
    });

    if (inpBuscar) {
        inpBuscar.addEventListener('input', () => {
            hideFeedback();
            productoSeleccionado = null;
            actualizarProveedoresPorProductoContexto();

            const query = normalizeText(inpBuscar.value.trim());
            if (!query.length) {
                setDropdownVisible(false);
                return;
            }

            const coincide = (producto) => normalizeText(producto.nombre).includes(query) || normalizeText(producto.codigo).includes(query);
            const results = getProductosDisponibles().filter(coincide).slice(0, 8);
            // Con proveedor elegido, los productos que coinciden pero no están asociados no se
            // ofrecen: se avisa en vez de dejar el buscador vacío sin explicación.
            const noAsociados = getProveedorSeleccionado()
                ? productos.filter(p => coincide(p) && !proveedorPermiteProducto(p.id))
                : [];

            renderDropdown(results, noAsociados);
        });

        inpBuscar.addEventListener('keydown', (event) => {
            if (event.key === 'Escape') {
                setDropdownVisible(false);
            }

            if ((event.key === 'ArrowDown' || event.key === 'ArrowUp') && !dropdown?.classList.contains('hidden')) {
                event.preventDefault();
                const total = opciones().length;
                if (!total) return;
                const actual = indiceActivo();
                const paso = event.key === 'ArrowDown' ? 1 : -1;
                activarOpcion(actual < 0 ? (paso > 0 ? 0 : total - 1) : (actual + paso + total) % total);
            }

            if (event.key === 'Enter') {
                // Enter en el buscador nunca envía la orden: elige el resultado activo (o el primero) o explica por qué no hay.
                event.preventDefault();
                const firstResult = opciones()[Math.max(0, indiceActivo())];
                if (firstResult) {
                    seleccionarProductoDesdeElemento(firstResult);
                } else if (!productoSeleccionado) {
                    agregarProducto();
                } else {
                    inpCantidad?.focus();
                }
            }
        });
    }

    dropdown?.addEventListener('click', (event) => {
        const item = event.target.closest('[data-id]');
        if (!item) return;
        seleccionarProductoDesdeElemento(item);
    });

    document.addEventListener('click', (event) => {
        if (!event.target.closest('#inp-buscar-producto') && !event.target.closest('#dropdown-productos')) {
            setDropdownVisible(false);
        }
    });

    btnAgregar?.addEventListener('click', agregarProducto);

    [inpCantidad, inpPrecio].forEach((input) => {
        input?.addEventListener('keydown', (event) => {
            if (event.key !== 'Enter') return;
            event.preventDefault();
            btnAgregar?.click();
        });
    });

    tbody?.addEventListener('click', (event) => {
        const button = event.target.closest('[data-remove]');
        if (!button) return;

        const index = parseInt(button.dataset.remove, 10);
        if (Number.isNaN(index)) return;

        const removed = filas[index];
        filas.splice(index, 1);
        renderTabla();
        calcularTotales({ revisarDescuento: true });
        actualizarProveedoresPorProductoContexto();

        if (removed) {
            showFeedback(`${removed.nombre} se quitó de la orden.`, {
                variant: 'warning',
                title: 'Producto eliminado'
            });
        }
    });

    form.addEventListener('submit', (event) => {
        const noPermitidos = getProductosNoPermitidosPorProveedor();
        if (!noPermitidos.length) return;

        event.preventDefault();
        const nombres = noPermitidos.map(fila => fila.nombre).join(', ');
        showFeedback(`Estos productos no están asociados al proveedor elegido: ${nombres}.`, {
            variant: 'error',
            title: 'Revisá proveedor y productos'
        });
    });

    inpDescuento?.addEventListener('input', () => calcularTotales());
    inpDescuento?.addEventListener('change', () => calcularTotales({ revisarDescuento: true }));

    // P-18: la fecha de emisión acepta lo mismo que el servidor (del 01/01/2000 a hoy; min y max en la vista). Lo que no entra se
    // avisa junto al campo con el mensaje del servidor, en lugar del globo del navegador, y se quita al corregirlo.
    function mensajeFechaEmision() {
        if (!inpFechaEmision) return '';
        const v = inpFechaEmision.validity;
        if (v.badInput) return 'Completá la fecha de emisión con el día, el mes y el año.';
        if (v.rangeUnderflow || v.rangeOverflow) return 'La fecha de emisión debe estar entre el 01/01/2000 y hoy.';
        return '';
    }

    function marcarFechaEmision(mostrar) {
        if (!inpFechaEmision || !errorFechaEmision) return;
        const mensaje = mensajeFechaEmision();
        const aLaVista = inpFechaEmision.getAttribute('aria-invalid') === 'true';
        if (!mensaje) {
            if (aLaVista) {
                inpFechaEmision.removeAttribute('aria-invalid');
                errorFechaEmision.textContent = '';
                describir(inpFechaEmision, errorFechaEmision.id, false);
            }
            return;
        }

        if (!mostrar && !aLaVista) return;
        inpFechaEmision.setAttribute('aria-invalid', 'true');
        errorFechaEmision.textContent = mensaje;
        describir(inpFechaEmision, errorFechaEmision.id, true);
    }

    inpFechaEmision?.addEventListener('input', () => marcarFechaEmision(false));
    inpFechaEmision?.addEventListener('change', () => marcarFechaEmision(true));
    inpFechaEmision?.addEventListener('invalid', (event) => {
        if (!errorFechaEmision) return;
        event.preventDefault();
        marcarFechaEmision(true);
        inpFechaEmision.focus();
    });

    // P-05: una orden a medio armar no se pierde sin aviso. Con productos cargados (al editar, con cambios sin guardar), salir por
    // «Cancelar», «‹ Volver a …», «Elegir otro proveedor» o la ruta de navegación pregunta antes (data-oc-salir en el enlace o en lo
    // que lo envuelve, como la vuelta del parcial compartido _VolverAlLugar), y cerrar la pestaña o navegar con
    // el navegador pide la confirmación propia del navegador (beforeunload). Mientras se envía la orden no se pregunta: el envío
    // en vuelo lo marca shared-ui.js (data-submitting, data-prevent-double-submit) y se libera si el envío no llega a salir.
    const esEdicion = !!form.querySelector('input[name="Id"]');
    const firma = () => JSON.stringify(Array.from(new FormData(form).entries())
        .filter(([nombre]) => nombre !== '__RequestVerificationToken'));
    let firmaInicial = '';
    let saliendo = false;

    function hayCambiosSinGuardar() {
        if (saliendo || form.dataset.submitting === '1') return false;
        return esEdicion ? firma() !== firmaInicial : filas.length > 0;
    }

    function avisoAlCerrar(event) {
        if (!hayCambiosSinGuardar()) return;
        event.preventDefault();
        event.returnValue = '';
    }

    // El aviso del navegador se escucha solo mientras hay algo que perder (un beforeunload permanente saca la página de la caché
    // de ida y vuelta de algunos navegadores).
    let vigilando = false;
    function vigilarSalida() {
        const hay = hayCambiosSinGuardar();
        if (hay && !vigilando) {
            window.addEventListener('beforeunload', avisoAlCerrar);
            vigilando = true;
        } else if (!hay && vigilando) {
            window.removeEventListener('beforeunload', avisoAlCerrar);
            vigilando = false;
        }
    }

    function mensajeSalida() {
        if (esEdicion) return 'Los cambios de esta orden todavía no se guardaron. Si salís ahora, se pierden.';
        const productosTexto = filas.length === 1 ? '1 producto cargado' : `${filas.length} productos cargados`;
        return `La orden tiene ${productosTexto} y todavía no se guardó. Si salís ahora, se pierde.`;
    }

    document.addEventListener('click', (event) => {
        const enlace = event.target instanceof Element ? event.target.closest('a[data-oc-salir], [data-oc-salir] a[href]') : null;
        if (!enlace || event.defaultPrevented || event.button !== 0
            || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        if (!hayCambiosSinGuardar()) return;

        event.preventDefault();
        window.TheBury.confirmAction(mensajeSalida(), () => {
            saliendo = true;
            window.location.assign(enlace.href);
        }, { title: 'Salir sin guardar', confirmLabel: 'Salir sin guardar', cancelLabel: 'Seguir editando' });
    });

    form.addEventListener('input', vigilarSalida);
    form.addEventListener('change', vigilarSalida);
    // Al volver con «Atrás» (bfcache) la orden sigue en pantalla: se vuelve a cuidar.
    window.addEventListener('pageshow', (event) => {
        if (!event.persisted) return;
        saliendo = false;
        vigilarSalida();
    });

    document.getElementById('banner-errores')?.focus();
    renderTabla();
    calcularTotales({ revisarDescuento: true });
    actualizarProveedoresPorProductoContexto();
    actualizarInfoProveedor();
    firmaInicial = firma();
    vigilarSalida();
})();
