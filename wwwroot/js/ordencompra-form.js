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
 * - Armar la orden sin perderla (S-07, tanda 4): la cantidad y el precio de cada línea se corrigen en la tabla; el proveedor se elige
 *   con el buscador compartido (_BuscadorProveedor, proveedor-buscador.js) y cambiarlo no borra las líneas: marca las que no son de
 *   ese proveedor; con permiso para editar proveedores, un producto que no es suyo se le agrega sin dejar la orden («Agregarlo a sus
 *   productos», POST OrdenCompra/AsociarProducto). Antes de enviar, lo que falta o no entra se junta en el resumen de errores
 *   (erp-errores.js, evento erp:validar). El servidor sigue siendo la autoridad de importes y asociaciones.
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
    const filaDescuento = document.getElementById('oc-total-descuento');
    const inpFechaEmision = document.getElementById('FechaEmision');
    const errorFechaEmision = document.getElementById('FechaEmision-error');
    const inpEntrega = document.getElementById('FechaEntregaEstimada');
    // El campo que se envía con el id del proveedor: el oculto del buscador (_BuscadorProveedor), el de un proveedor fijo o, en
    // pantallas viejas, un <select>. Se escucha su change.
    const selectProveedor = document.getElementById('ProveedorId');
    const textoProveedor = document.getElementById('ProveedorId-buscar');
    // S-07: solo con permiso para editar proveedores (el servidor pone la dirección).
    const urlAsociar = form.closest('[data-oc-asociar-url]')?.dataset.ocAsociarUrl || '';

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

    // A-4: sin permiso para ver el costo, el servidor no manda precioCompra (null): el buscador no lo muestra y el precio se escribe.
    function mapProducto(producto) {
        const costo = producto?.precioCompra ?? producto?.PrecioCompra;
        return {
            id: parseInt(producto?.id ?? producto?.Id ?? 0, 10) || 0,
            nombre: `${producto?.nombre ?? producto?.Nombre ?? ''}`,
            codigo: `${producto?.codigo ?? producto?.Codigo ?? ''}`,
            precioCompra: costo == null ? null : (parseFloat(costo) || 0),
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
            activo: (proveedor?.activo ?? proveedor?.Activo) !== false,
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

    // Un nombre al final de la oración lleva su punto, salvo que ya termine en punto («S.R.L.», «S.A.»).
    function conPunto(texto) {
        return String(texto).endsWith('.') ? texto : texto + '.';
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

    function unidades(cantidad) {
        return `${unidadesTexto(cantidad)} unidad${cantidad === 1 ? '' : 'es'}`;
    }

    // Formato de los campos hidden que viajan al servidor (Detalles[i].PrecioUnitario/Subtotal, Subtotal, Descuento,
    // Iva, Total): dos decimales con COMA y sin separador de miles ("1234,56"). El servidor los lee con
    // DecimalModelBinder, que acepta coma o punto sin depender de la cultura (verificado: "1234,56" se guarda 1234.56).
    // Los inputs visibles type="number" (la cantidad y el precio de cada línea, el precio para agregar y el descuento) trabajan
    // con punto, porque así los entrega el navegador; solo alimentan el cálculo y los ocultos, y no se envían (no tienen name).
    function numForPost(value) {
        return num(value).replace('.', ',');
    }

    // Un importe ambiguo («1.500») o mal escrito que todavía no se corrigió (lo sabe input-rules.js). Sin input-rules (harness),
    // ninguno queda pendiente.
    function sinCorregir(campo) {
        return !!campo && typeof window.montoSinCorregir === 'function' && !!window.montoSinCorregir(campo);
    }

    function getProveedorIdSeleccionado() {
        return parseInt(selectProveedor?.value || '0', 10) || 0;
    }

    function getProveedorSeleccionado() {
        const proveedorId = getProveedorIdSeleccionado();
        return proveedores.find(proveedor => proveedor.id === proveedorId) || null;
    }

    // Lo mismo que valida el servidor al guardar: un proveedor sin productos asociados acepta cualquiera; con productos asociados,
    // solo esos.
    function proveedorPermiteProducto(productoId, proveedor = getProveedorSeleccionado()) {
        if (!proveedor || !proveedor.productoIds.length) return true;

        return proveedor.productoIds.includes(productoId);
    }

    function getProductosDisponibles() {
        const proveedor = getProveedorSeleccionado();
        if (!proveedor || !proveedor.productoIds.length) return productos;

        const productoIdsPermitidos = new Set(proveedor.productoIds);
        return productos.filter(producto => productoIdsPermitidos.has(producto.id));
    }

    // El buscador de proveedor pone primero a los que tienen el producto traído o el primero de la orden (ProveedoresApi).
    function actualizarProductoDelBuscador() {
        if (!textoProveedor) return;
        const productoId = filas[0]?.productoId || productoSeleccionado?.id || 0;
        if (productoId > 0) textoProveedor.setAttribute('data-proveedor-producto', String(productoId));
        else textoProveedor.removeAttribute('data-proveedor-producto');
    }

    let sinProveedorParaProducto = false;

    // P-06: sin proveedor elegido, el producto elegido tiene que poder comprársele a alguien: a uno que lo tenga asociado o a uno
    // sin productos asociados (el servidor los acepta). Si no hay ninguno y no se puede asociar acá, agregarlo no lleva a nada.
    function actualizarProveedoresPorProductoContexto() {
        sinProveedorParaProducto = false;
        btnAgregar?.removeAttribute('aria-disabled');
        actualizarProductoDelBuscador();
        if (getProveedorIdSeleccionado() > 0 || !proveedores.length || !productoSeleccionado) return;

        const alguno = proveedores.some(proveedor => proveedor.activo && proveedorPermiteProducto(productoSeleccionado.id, proveedor));
        if (alguno) return;

        if (urlAsociar) {
            showFeedback('Ningún proveedor tiene este producto asociado. Agregalo a la orden y elegí el proveedor arriba: después lo vas a poder agregar a sus productos desde su línea.', {
                variant: 'warning',
                title: 'Sin proveedores asociados',
                sticky: true
            });
            return;
        }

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
        // El texto del buscador de proveedor lo lleva como descripción mientras hay algo que decir.
        if (textoProveedor) describir(textoProveedor, proveedorInfo.id, !!proveedor);
        if (!proveedor) {
            proveedorInfo.textContent = '';
            return;
        }

        const cantidad = getProductosDisponibles().length;
        const texto = proveedor.productoIds.length
            ? `El buscador de productos ofrece ${cantidad} producto${cantidad === 1 ? '' : 's'} asociado${cantidad === 1 ? '' : 's'} a este proveedor.`
            : 'Este proveedor no tiene productos asociados: el buscador de productos ofrece todo el catálogo.';
        // Una orden ya hecha conserva su proveedor aunque esté inactivo; el servidor no deja pasarla a otro inactivo.
        proveedorInfo.textContent = proveedor.activo ? texto : `${texto} Está inactivo: esta orden se puede editar, pero no se le hacen órdenes nuevas.`;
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

    // Los productos que coinciden pero no son del proveedor elegido. Con permiso para editar proveedores, cada uno se le puede
    // agregar sin dejar la orden (S-07); sin el permiso, el aviso de siempre con el enlace a la ficha del proveedor.
    function avisoNoAsociados(sinAsociar, hayResultados) {
        const proveedor = getProveedorSeleccionado();
        const nombreProveedor = proveedor ? esc(proveedor.nombre) : 'el proveedor elegido';
        const titulo = `${hayResultados ? 'Otros productos coinciden' : 'Hay productos que coinciden'}, pero no están asociados a ${nombreProveedor}:`;
        const resto = sinAsociar.length > 3 ? sinAsociar.length - 3 : 0;

        if (urlAsociar && proveedor) {
            const items = sinAsociar.slice(0, 3).map(p => `
                <li class="oc-dropdown__aviso-item">
                    <span class="oc-dropdown__aviso-producto">${esc(`${p.nombre} (${p.codigo})`)}</span>
                    <button type="button" class="btn-erp-secondary btn-erp-sm" data-oc-asociar="${p.id}"
                            aria-label="Agregarlo a sus productos y seguir: ${esc(p.nombre)}">Agregarlo a sus productos y seguir</button>
                </li>`).join('');
            return `
            <div class="oc-dropdown__aviso" role="note">
                <p class="oc-dropdown__aviso-titulo">${titulo}</p>
                <ul class="oc-dropdown__aviso-items">${items}</ul>
                ${resto ? `<p class="oc-dropdown__aviso-lista">Y ${resto} más: escribí más del nombre o el código para encontrarlo.</p>` : ''}
            </div>`;
        }

        const lista = sinAsociar.slice(0, 3).map(p => esc(`${p.nombre} (${p.codigo})`)).join(', ');
        // P-05: el enlace abre de verdad en otra pestaña (como dice su ícono), así la orden que se está armando no se pierde.
        return `
            <div class="oc-dropdown__aviso" role="note">
                <p class="oc-dropdown__aviso-titulo">${titulo}</p>
                <p class="oc-dropdown__aviso-lista">${lista}${resto ? ` y ${resto} más` : ''}.</p>
                <a href="/Proveedor/Details/${getProveedorIdSeleccionado()}" target="_blank" rel="noopener" class="oc-dropdown__aviso-enlace" data-oc-pestana-nueva>
                    Asociarlos desde el proveedor${PESTANA_NUEVA}
                </a>
            </div>`;
    }

    function renderDropdown(results, noAsociados) {
        if (!dropdown) return;

        const sinAsociar = noAsociados || [];

        if (!results.length && !sinAsociar.length) {
            dropdown.innerHTML = '';
            setDropdownVisible(false);
            return;
        }

        // A-4: el costo se muestra solo si el servidor lo mandó.
        const items = results.map((producto) => `
            <button type="button"
                    role="option"
                    id="oc-opcion-${producto.id}"
                    aria-selected="false"
                    tabindex="-1"
                    class="oc-option w-full px-4 py-3 text-left hover:bg-slate-100 dark:hover:bg-slate-700 flex justify-between items-center gap-4 transition-colors"
                    data-id="${producto.id}">
                <span class="min-w-0">
                    <span class="oc-option__nombre" title="${esc(producto.nombre)}">${esc(producto.nombre)}</span>
                    <span class="oc-option__dato">${esc(producto.codigo)}</span>
                </span>
                ${producto.precioCompra == null ? '' : `<span class="oc-option__precio">${money(producto.precioCompra)}</span>`}
            </button>
        `).join('');

        const aviso = sinAsociar.length ? avisoNoAsociados(sinAsociar, results.length > 0) : '';

        // El listbox contiene solo opciones: el aviso (con enlace o botones) queda fuera de él.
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

    function elegirProducto(producto) {
        if (!producto) return;
        productoSeleccionado = {
            id: producto.id,
            nombre: producto.nombre,
            codigo: producto.codigo,
            precio: producto.precioCompra || 0,
            porcentajeIva: producto.porcentajeIva || 0
        };

        if (inpBuscar) inpBuscar.value = productoSeleccionado.nombre;
        // A-4: sin costo, el precio queda vacío para escribirlo.
        if (inpPrecio) inpPrecio.value = productoSeleccionado.precio > 0 ? productoSeleccionado.precio.toFixed(2) : '';

        hideFeedback();
        setDropdownVisible(false);
        actualizarProveedoresPorProductoContexto();

        // Teclado: elegir el producto lleva directo a Cantidad.
        if (inpCantidad) {
            inpCantidad.focus();
            inpCantidad.select();
        }
    }

    function seleccionarProductoDesdeElemento(item) {
        elegirProducto(productos.find(p => p.id === parseInt(item.dataset.id, 10)));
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
            // Si el precio cambió, se corrige en la fila (S-07).
            const antes = existente.cantidad;
            existente.cantidad += cantidad;
            existente.subtotal = existente.cantidad * existente.precio;
            existente.porcentajeIva = productoSeleccionado.porcentajeIva;
            const campo = existente.tr?.querySelector('[data-oc-linea="cantidad"]');
            if (campo) campo.value = String(existente.cantidad);

            const total = unidades(existente.cantidad);
            const suma = `se sumaron las cantidades (${unidadesTexto(antes)} + ${unidadesTexto(cantidad)}) y ahora son ${total} a ${money(existente.precio)}`;
            const mismoPrecio = num(existente.precio) === num(precio);
            showFeedback(mismoPrecio
                ? `«${existente.nombre}» ya estaba en la orden: ${suma}.`
                : `«${existente.nombre}» ya estaba en la orden a ${money(existente.precio)}: ${suma}. No se usó el precio que escribiste (${money(precio)}). Si el precio cambió, corregilo en la fila.`, {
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
        // Ya hay al menos un producto: el aviso de «falta agregar uno» del resumen de errores no corre más.
        inpBuscar?.setCustomValidity('');

        if (inpBuscar) {
            inpBuscar.value = '';
            if (!existente) inpBuscar.focus();
        }

        if (inpCantidad) inpCantidad.value = '1';
        if (inpPrecio) inpPrecio.value = '';

        renderTabla();
        calcularTotales({ revisarDescuento: true });
        actualizarProveedoresPorProductoContexto();

        // El foco va a la línea que cambió, para ver el resultado (y, con Tab, su cantidad, su precio y su «Quitar»).
        if (existente) {
            const fila = tbody?.querySelector(`tr[data-producto-id="${productoId}"]`);
            if (fila) {
                tbody.querySelectorAll('tr[data-oc-repetida]').forEach(tr => tr.removeAttribute('data-oc-repetida'));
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

    // ── Líneas (S-07): cantidad y precio se corrigen en la tabla ───────────────────────────────────────────────────────────────
    // Cada línea tiene su fila (fila.tr), que se crea una sola vez: escribir en una línea no redibuja la tabla, así lo escrito (y un
    // importe ambiguo sin corregir, P-17) se queda como está. Los ocultos Detalles[i].* llevan el último valor válido, con coma.
    function crearFila(fila) {
        const tr = document.createElement('tr');
        tr.dataset.productoId = String(fila.productoId);
        const id = fila.productoId;
        // La fila de la tabla de Clientes (erp-listado.css): el producto en erp-listado__cliente (la fila no abre nada), el subtotal
        // en erp-listado__total y, en la tarjeta del teléfono, el rótulo de cada número (erp-listado__solo-tarjeta).
        tr.innerHTML = `
            <td data-col="producto">
                <span class="erp-listado__cliente">${esc(fila.nombre)}</span>
                <span class="erp-listado__dato">${esc(fila.codigo)}</span>
                <div class="oc-linea__aviso" id="oc-linea-aviso-${id}" data-oc-linea-aviso hidden></div>
                <input type="hidden" data-campo="Id" value="${fila.id || 0}" />
                <input type="hidden" data-campo="ProductoId" value="${fila.productoId}" />
                <input type="hidden" data-campo="ProductoNombre" value="${esc(fila.nombre)}" />
                <input type="hidden" data-campo="ProductoCodigo" value="${esc(fila.codigo)}" />
                <input type="hidden" data-campo="Cantidad" value="${fila.cantidad}" />
                <input type="hidden" data-campo="PrecioUnitario" value="${numForPost(fila.precio)}" />
                <input type="hidden" data-campo="Subtotal" value="${numForPost(fila.subtotal)}" />
            </td>
            <td data-col="cantidad" class="erp-tabla__num">
                <span class="erp-listado__solo-tarjeta" aria-hidden="true">Cantidad</span>
                <input type="number" id="oc-linea-cantidad-${id}" data-oc-linea="cantidad" class="input-erp oc-linea__campo"
                       min="1" step="1" inputmode="numeric" required value="${fila.cantidad}" aria-label="Cantidad de ${esc(fila.nombre)}" />
            </td>
            <td data-col="precio" class="erp-tabla__num">
                <span class="erp-listado__solo-tarjeta" aria-hidden="true">Precio</span>
                <input data-rule="monto" type="number" id="oc-linea-precio-${id}" data-oc-linea="precio" class="input-erp oc-linea__campo"
                       min="0.01" step="0.01" required value="${fila.precio > 0 ? num(fila.precio) : ''}" placeholder="0,00" aria-label="Precio de ${esc(fila.nombre)}" />
            </td>
            <td data-col="total" class="erp-tabla__num"><span class="erp-listado__total">${money(fila.subtotal)}</span></td>
            <td class="erp-listado__acciones">
                <button type="button" data-remove="0" aria-label="Quitar ${esc(fila.nombre)}" class="btn-erp-ghost btn-erp-sm">
                    <span class="material-symbols-outlined" aria-hidden="true">delete</span>
                    Quitar
                </button>
            </td>
        `;
        return tr;
    }

    function campoLinea(fila, cual) {
        return fila.tr?.querySelector(`[data-oc-linea="${cual}"]`) || null;
    }

    // Los mismos controles que al agregar: cantidad entera mayor que cero y precio mayor que cero. El mensaje va al resumen de
    // errores (erp-errores.js lo toma de setCustomValidity) y no cambia lo escrito.
    function mensajeCantidad(fila, campo) {
        if (!campo) return '';
        if (campo.validity.badInput) return `Cantidad de «${fila.nombre}»: escribí un número.`;
        if (campo.value.trim() === '') return `Cantidad de «${fila.nombre}»: escribí cuántas unidades.`;
        const cantidad = Number(campo.value);
        if (!Number.isInteger(cantidad)) return `Cantidad de «${fila.nombre}»: escribí un número entero, sin decimales.`;
        if (cantidad <= 0) return `Cantidad de «${fila.nombre}»: tiene que ser mayor que cero.`;
        return '';
    }

    function mensajePrecio(fila, campo) {
        // Un importe ambiguo lo avisa y lo frena input-rules.js (con su propio mensaje junto al campo).
        if (!campo || sinCorregir(campo)) return '';
        if (campo.validity.badInput) return `Precio de «${fila.nombre}»: escribí el importe sin separador de miles, por ejemplo 1500 o 1500,50.`;
        const precio = parseFloat(campo.value);
        if (!(precio > 0)) return `Precio de «${fila.nombre}»: escribí un precio mayor que cero.`;
        if (campo.validity.stepMismatch) return `Precio de «${fila.nombre}»: usá hasta dos decimales.`;
        return '';
    }

    // OC-11: la línea de un producto que no es del proveedor elegido no se borra; se marca y, al enviar, el resumen la nombra.
    function mensajeAsociacion(fila) {
        const proveedor = getProveedorSeleccionado();
        if (proveedorPermiteProducto(fila.productoId, proveedor)) return '';
        return urlAsociar
            ? `«${fila.nombre}» no está asociado a ${proveedor.nombre}: tocá «Agregarlo a sus productos» en su línea o quitalo de la orden.`
            : `«${fila.nombre}» no está asociado a ${conPunto(proveedor.nombre)} Pedile a quien administra los proveedores que lo asocie, o quitalo de la orden.`;
    }

    // Lee lo escrito en la línea: lo válido pasa a la línea (y a sus ocultos); lo que falta corregir deja el subtotal en «—».
    function leerLinea(fila) {
        const campoCantidad = campoLinea(fila, 'cantidad');
        const campoPrecio = campoLinea(fila, 'precio');
        const errorCantidad = mensajeCantidad(fila, campoCantidad);
        const errorPrecio = mensajePrecio(fila, campoPrecio);
        const ambiguo = sinCorregir(campoPrecio);

        if (campoCantidad && !errorCantidad) fila.cantidad = Number(campoCantidad.value);
        if (campoPrecio && !errorPrecio && !ambiguo) fila.precio = parseFloat(campoPrecio.value);
        fila.pendiente = !!errorCantidad || !!errorPrecio || ambiguo;
        fila.subtotal = fila.cantidad * fila.precio;

        campoCantidad?.setCustomValidity(errorCantidad || mensajeAsociacion(fila));
        campoPrecio?.setCustomValidity(errorPrecio);
        pintarLinea(fila);
    }

    function pintarLinea(fila) {
        const tr = fila.tr;
        if (!tr) return;
        const poner = (campo, valor) => {
            const oculto = tr.querySelector(`input[data-campo="${campo}"]`);
            if (oculto) oculto.value = valor;
        };
        poner('Cantidad', String(fila.cantidad));
        poner('PrecioUnitario', numForPost(fila.precio));
        poner('Subtotal', numForPost(fila.subtotal));
        const total = tr.querySelector('.erp-listado__total');
        const texto = fila.pendiente ? '—' : money(fila.subtotal);
        if (total && total.textContent !== texto) total.textContent = texto;
    }

    // Nombres Detalles[i].* y el índice de «Quitar» según el orden de las líneas.
    function numerar() {
        filas.forEach((fila, index) => {
            fila.tr.querySelectorAll('input[data-campo]').forEach((oculto) => {
                oculto.name = `Detalles[${index}].${oculto.dataset.campo}`;
            });
            const quitar = fila.tr.querySelector('[data-remove]');
            if (quitar) quitar.dataset.remove = String(index);
        });
    }

    // La marca de las líneas que no son del proveedor elegido, con la acción para resolverla.
    function marcarLineas() {
        const proveedor = getProveedorSeleccionado();
        filas.forEach((fila) => {
            const tr = fila.tr;
            if (!tr) return;
            const noAsociada = !proveedorPermiteProducto(fila.productoId, proveedor);
            const aviso = tr.querySelector('[data-oc-linea-aviso]');
            const clave = noAsociada ? `${proveedor.id}` : '';
            if (aviso && aviso.dataset.clave !== clave) {
                aviso.dataset.clave = clave;
                aviso.hidden = !noAsociada;
                aviso.innerHTML = noAsociada
                    ? `<p class="oc-linea__aviso-texto"><span class="material-symbols-outlined" aria-hidden="true">link_off</span>No está asociado a ${esc(conPunto(proveedor.nombre))}</p>`
                        + (urlAsociar
                            ? `<button type="button" class="btn-erp-secondary btn-erp-sm" data-oc-asociar="${fila.productoId}" aria-label="Agregarlo a sus productos: ${esc(fila.nombre)}">Agregarlo a sus productos</button>`
                            : '<p class="oc-linea__aviso-ayuda">Pedile a quien administra los proveedores que lo asocie, o quitalo de la orden.</p>')
                    : '';
            }
            tr.toggleAttribute('data-oc-no-asociado', noAsociada);
            leerLinea(fila);
        });
    }

    function renderTabla() {
        if (!tbody) return;

        if (lblProductos) {
            const total = filas.reduce((sum, fila) => sum + fila.cantidad, 0);
            lblProductos.textContent = filas.length
                ? `${filas.length} · ${unidades(total)}`
                : 'Sin productos';
        }

        const vigentes = new Set(filas.map(fila => fila.tr).filter(Boolean));
        Array.from(tbody.children).forEach((tr) => {
            if (!vigentes.has(tr)) tr.remove();
        });

        if (!filas.length) {
            tbody.appendChild(crearEmptyState());
            actualizarProductoDelBuscador();
            return;
        }

        // Las líneas nuevas van al final; las que ya estaban no se mueven (moverlas les sacaría el foco).
        filas.forEach((fila) => {
            if (!fila.tr) {
                fila.tr = crearFila(fila);
                tbody.appendChild(fila.tr);
            }
        });
        numerar();
        marcarLineas();
        actualizarProductoDelBuscador();
    }

    function quitarLinea(index) {
        const removed = filas[index];
        if (!removed) return;
        filas.splice(index, 1);
        renderTabla();
        calcularTotales({ revisarDescuento: true });
        actualizarProveedoresPorProductoContexto();

        showFeedback(`${removed.nombre} se quitó de la orden.`, {
            variant: 'warning',
            title: 'Producto eliminado'
        });
        // S-07: el foco queda en la línea siguiente (su «Quitar») o, si no hay, en el buscador.
        const siguiente = filas[index] || filas[index - 1];
        const destino = siguiente?.tr?.querySelector('[data-remove]') || inpBuscar;
        destino?.focus();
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
    // P-17: con una línea o el descuento sin corregir, los importes muestran «—» en lugar de un número falso.
    function calcularTotales(options = {}) {
        const subtotal = filas.reduce((sum, fila) => sum + fila.subtotal, 0);
        const descuento = Math.max(0, parseFloat(inpDescuento?.value || '0') || 0);
        const total = Math.max(0, subtotal - descuento);
        const pendiente = filas.some(fila => fila.pendiente) || sinCorregir(inpDescuento);
        avisarDescuento(subtotal, descuento, options.revisarDescuento);
        const factorDescuento = subtotal > 0 ? total / subtotal : 0;
        const iva = filas.reduce((sum, fila) => {
            const pct = fila.porcentajeIva || 0;
            if (pct <= 0) return sum;
            const base = fila.subtotal * factorDescuento;
            return sum + (base - base / (1 + pct / 100));
        }, 0);

        const poner = (el, texto) => { if (el && el.textContent !== texto) el.textContent = texto; };
        poner(lblSubtotal, pendiente ? '—' : money(subtotal));
        poner(lblDescuento, `- ${money(descuento)}`);
        poner(lblIva, pendiente ? '—' : money(iva));
        poner(lblTotal, pendiente ? '—' : money(total));
        // El descuento aparece en el total solo si hay uno (S-07).
        if (filaDescuento) filaDescuento.hidden = !(descuento > 0);
        if (lblProductos && filas.length) {
            poner(lblProductos, `${filas.length} · ${unidades(filas.reduce((sum, fila) => sum + fila.cantidad, 0))}`);
        }

        if (hdnSubtotal) hdnSubtotal.value = numForPost(subtotal);
        if (hdnDescuento) hdnDescuento.value = numForPost(descuento);
        if (hdnIva) hdnIva.value = numForPost(iva);
        if (hdnTotal) hdnTotal.value = numForPost(total);

        // Cada cambio de productos o importes pasa por acá: decide si salir de la pantalla pregunta antes (P-05).
        vigilarSalida();
    }

    // ── S-07: asociar un producto al proveedor sin dejar la orden ─────────────────────────────────────────────────────────────
    function pedirAsociar(productoId, desdeBuscador) {
        const proveedor = getProveedorSeleccionado();
        const producto = productos.find(p => p.id === productoId) || filas.find(f => f.productoId === productoId);
        if (!urlAsociar || !proveedor || !producto) return;
        setDropdownVisible(false);
        const vuelta = desdeBuscador ? inpBuscar : filas.find(f => f.productoId === productoId)?.tr?.querySelector('[data-oc-asociar]');

        window.TheBury.confirmAction(
            `«${producto.nombre}» va a quedar entre los productos de ${conPunto(proveedor.nombre)} La orden sigue como está y todavía no se guarda.`,
            () => asociar(proveedor, productoId, producto.nombre, desdeBuscador),
            { title: 'Agregarlo a los productos del proveedor', confirmLabel: 'Agregarlo a sus productos', cancelLabel: 'Cancelar' });
        // Si se cancela, el foco vuelve a donde estaba (lo devuelve el diálogo; si no hay diálogo, acá).
        if (!document.getElementById('confirmModal')) vuelta?.focus();
    }

    async function asociar(proveedor, productoId, nombre, desdeBuscador) {
        const token = form.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
        const datos = new URLSearchParams({
            proveedorId: String(proveedor.id),
            productoId: String(productoId),
            __RequestVerificationToken: token
        });
        let respuesta = null;
        let cuerpo = null;
        try {
            respuesta = await fetch(urlAsociar, {
                method: 'POST',
                body: datos,
                credentials: 'same-origin',
                // Una sesión vencida redirige al ingreso: no se sigue (la orden no se pierde y se avisa).
                redirect: 'manual',
                headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' }
            });
            if ((respuesta.headers.get('content-type') || '').includes('json')) cuerpo = await respuesta.json();
        } catch (error) {
            cuerpo = null;
        }

        if (!respuesta || !respuesta.ok || !cuerpo?.success) {
            showFeedback(cuerpo?.error || `No se pudo agregar «${nombre}» a los productos de ${conPunto(proveedor.nombre)} Revisá la conexión y probá de nuevo: la orden sigue como estaba.`, {
                variant: 'error',
                title: 'No se agregó el producto'
            });
            return;
        }

        if (!proveedor.productoIds.includes(productoId)) proveedor.productoIds.push(productoId);
        marcarLineas();
        calcularTotales();
        actualizarInfoProveedor();
        showFeedback(`${cuerpo.mensaje} Seguí con la orden.`, {
            variant: 'success',
            title: 'Producto agregado al proveedor'
        });

        if (desdeBuscador) {
            elegirProducto(productos.find(p => p.id === productoId));
        } else {
            campoLinea(filas.find(f => f.productoId === productoId) || {}, 'cantidad')?.focus();
        }
    }

    document.querySelectorAll('[data-dismiss-target]').forEach((button) => {
        button.addEventListener('click', () => {
            const targetId = button.getAttribute('data-dismiss-target');
            if (!targetId) return;
            document.getElementById(targetId)?.remove();
        });
    });

    feedbackClose?.addEventListener('click', hideFeedback);

    // OC-11: cambiar de proveedor no borra las líneas; las que no son suyas quedan marcadas con lo que hay que hacer.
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
        marcarLineas();
        calcularTotales();
        setDropdownVisible(false);

        const proveedor = getProveedorSeleccionado();
        const noAsociadas = getProductosNoPermitidosPorProveedor();
        if (proveedor && noAsociadas.length) {
            const cuantos = noAsociadas.length === 1 ? '1 producto de la orden no está asociado' : `${noAsociadas.length} productos de la orden no están asociados`;
            showFeedback(`${cuantos} a ${conPunto(proveedor.nombre)} Las líneas siguen en la orden, marcadas: ${urlAsociar ? 'agregalos a sus productos desde cada línea' : 'pedí que los asocien'} o quitalos antes de guardar.`, {
                variant: 'warning',
                title: 'Revisá los productos marcados'
            });
        }
    });

    // Proveedor fijo (vino desde su ficha): «Elegir otro proveedor» muestra el buscador acá mismo, con las líneas como estaban.
    document.querySelector('[data-oc-elegir-otro]')?.addEventListener('click', () => {
        const fijo = document.querySelector('[data-oc-proveedor-fijo]');
        const buscador = document.getElementById('oc-alta-buscador-proveedor');
        if (!buscador) return;
        buscador.hidden = false;
        if (fijo) fijo.hidden = true;
        // Ya no viene fijo: si el servidor rechaza la orden, vuelve con el buscador.
        form.querySelector('[data-oc-proveedor-fijo-valor]')?.setAttribute('disabled', '');
        if (textoProveedor) {
            textoProveedor.focus();
            textoProveedor.select();
        }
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

            if (event.key === 'Enter' && !event.isComposing) {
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
        const asociarBoton = event.target.closest('[data-oc-asociar]');
        if (asociarBoton) {
            pedirAsociar(parseInt(asociarBoton.dataset.ocAsociar, 10), true);
            return;
        }
        const item = event.target.closest('[data-id]');
        if (!item) return;
        seleccionarProductoDesdeElemento(item);
    });

    // Escape en un botón del aviso cierra la lista y vuelve al buscador.
    dropdown?.addEventListener('keydown', (event) => {
        if (event.key !== 'Escape') return;
        setDropdownVisible(false);
        inpBuscar?.focus();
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

    // La cantidad y el precio para agregar no son de la orden (form="oc-agregar"): ese formulario nunca se envía.
    document.getElementById('oc-agregar')?.addEventListener('submit', (event) => event.preventDefault());

    tbody?.addEventListener('click', (event) => {
        const asociarBoton = event.target.closest('[data-oc-asociar]');
        if (asociarBoton) {
            pedirAsociar(parseInt(asociarBoton.dataset.ocAsociar, 10), false);
            return;
        }

        const button = event.target.closest('[data-remove]');
        if (!button) return;

        const index = parseInt(button.dataset.remove, 10);
        if (Number.isNaN(index)) return;
        quitarLinea(index);
    });

    function filaDe(campo) {
        const tr = campo.closest('tr[data-producto-id]');
        return tr ? filas.find(fila => fila.tr === tr) : null;
    }

    // Escribir en una línea actualiza su subtotal y el total al momento; lo que no entra se avisa al enviar (resumen de errores).
    tbody?.addEventListener('input', (event) => {
        const campo = event.target.closest('[data-oc-linea]');
        const fila = campo && filaDe(campo);
        if (!fila) return;
        leerLinea(fila);
        calcularTotales();
    });

    tbody?.addEventListener('change', (event) => {
        const campo = event.target.closest('[data-oc-linea]');
        const fila = campo && filaDe(campo);
        if (!fila) return;
        leerLinea(fila);
        calcularTotales({ revisarDescuento: true });
    });

    // Enter en una línea confirma lo escrito y no envía la orden.
    tbody?.addEventListener('keydown', (event) => {
        if (event.key !== 'Enter' || event.isComposing || !event.target.closest('[data-oc-linea]')) return;
        event.preventDefault();
        event.target.dispatchEvent(new Event('change', { bubbles: true }));
    });

    // La marca de la línea repetida (P-16) se va cuando el foco sale de ella.
    tbody?.addEventListener('focusout', (event) => {
        const tr = event.target.closest?.('tr[data-oc-repetida]');
        if (tr && !tr.contains(event.relatedTarget)) tr.removeAttribute('data-oc-repetida');
    });

    // Sin el resumen de errores (erp-errores.js), los productos que no son del proveedor frenan el envío con el aviso de siempre.
    // Con el resumen, los nombra él (setCustomValidity en la cantidad de cada línea, erp:validar).
    form.addEventListener('submit', (event) => {
        if (form.hasAttribute('data-erp-errores') && form.noValidate) return;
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
    // avisa junto al campo con el mensaje del servidor, en lugar del globo del navegador, y se quita al corregirlo. El mismo texto
    // va al resumen de errores (setCustomValidity).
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
        inpFechaEmision.setCustomValidity(mensaje);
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
        // Con el resumen de errores el foco va al resumen; sin él, al campo.
        if (!form.noValidate) inpFechaEmision.focus();
    });

    // La entrega estimada no puede ser de un día pasado (fecha-defaults.js le pone el mínimo de hoy).
    function revisarEntrega() {
        if (!inpEntrega) return;
        inpEntrega.setCustomValidity(inpEntrega.validity.rangeUnderflow ? 'Entrega estimada: tiene que ser hoy o un día posterior.' : '');
    }
    inpEntrega?.addEventListener('input', revisarEntrega);

    // OC-14: antes de enviar, erp-errores.js pregunta (erp:validar) y junta todo en un solo resumen, con un enlace a cada campo.
    form.addEventListener('erp:validar', () => {
        marcarFechaEmision(true);
        revisarEntrega();
        filas.forEach(leerLinea);
        // Sin productos el servidor rechaza la orden: se dice antes, con un enlace al buscador.
        inpBuscar?.setCustomValidity(filas.length ? '' : 'Agregá al menos un producto a la orden: buscalo por nombre o código.');
    });

    // Con el resumen del navegador a la vista, el del servidor (de un envío anterior) se retira: hay uno solo.
    document.addEventListener('submit', (event) => {
        if (event.target === form && form.querySelector('[data-erp-resumen-errores]')) {
            document.getElementById('banner-errores')?.remove();
        }
    });

    // P-05: una orden a medio armar no se pierde sin aviso. Con productos cargados (al editar, con cambios sin guardar), salir por
    // «Cancelar», «‹ Volver a …» o la ruta de navegación pregunta antes (data-oc-salir en el enlace o en lo que lo envuelve, como
    // la vuelta del parcial compartido _VolverAlLugar), y cerrar la pestaña o navegar con el navegador pide la confirmación propia
    // del navegador (beforeunload). «Elegir otro proveedor» ya no sale de la pantalla (OC-11). Mientras se envía la orden no se
    // pregunta: el envío en vuelo lo marca shared-ui.js (data-submitting, data-prevent-double-submit) y se libera si el envío no
    // llega a salir.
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
