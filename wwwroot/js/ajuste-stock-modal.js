/**
 * ajuste-stock-modal.js
 * Diálogo «Ajustar stock» (_AjusteStockModal.cshtml). El envío es un POST real de formulario: este script abre y cierra
 * el diálogo, busca el producto cuando la pantalla no lo fija, muestra en cuánto queda el stock, arma la confirmación
 * (stock actual → resultante) y, si el servidor rechazó el envío, lo reabre con lo escrito.
 * Desde la lista de productos, el panel «Producto» y el formulario de edición se abre con el producto ya elegido:
 * InvAjusteStock.abrirPara({ id, nombre, codigo, stock }) o el evento «inventario:ajustar-stock» con esos datos.
 * Un botón también puede traerlo en sus atributos (fila de una alerta): data-ajuste-stock-producto="id" con
 * data-producto-nombre, data-producto-codigo y data-stock-actual.
 */

/** Confirmación de un movimiento de stock (qué cambia y cómo queda). La usan el diálogo y el formulario de la ficha. */
window.InvAjusteStock = (() => {
    const numero = (valor) => Number(valor).toLocaleString('es-AR', { maximumFractionDigits: 2 });

    function resultante(tipo, cantidad, actual) {
        const valor = Number(cantidad);
        if (actual === null || cantidad === '' || Number.isNaN(valor)) return null;
        if (tipo === 'Entrada') return actual + valor;
        if (tipo === 'Salida') return actual - valor;
        return valor;
    }

    /** datos: { producto, tipo: 'Entrada'|'Salida'|'Ajuste', tipoTexto?, cantidad: string, actual: number|null } */
    function configurar(formulario, datos) {
        const nuevo = resultante(datos.tipo, datos.cantidad, datos.actual);
        const filas = [
            ['Producto', datos.producto || '—'],
            ['Movimiento', datos.tipoTexto || datos.tipo],
            ['Cantidad', datos.cantidad === '' ? '—' : numero(datos.cantidad)]
        ];
        if (nuevo !== null) filas.push(['Stock', numero(datos.actual) + ' → ' + numero(nuevo)]);
        filas.push({ etiqueta: 'Motivo', campo: 'Motivo' });
        formulario.setAttribute('data-inv-confirm', JSON.stringify({
            titulo: '¿Registrar este movimiento de stock?',
            datos: filas,
            avisos: [nuevo !== null && nuevo < 0 ? 'No hay stock suficiente: el servidor va a rechazar este movimiento.' : ''],
            consecuencias: [
                datos.tipo === 'Ajuste' ? 'El stock queda fijado en la cantidad indicada, sin sumar ni restar.' : 'El stock del producto cambia de inmediato.',
                'Queda un movimiento registrado con tu usuario. No modifica unidades con número de serie.'
            ],
            etiquetaConfirmar: 'Registrar movimiento',
            tono: 'primario'
        }));
    }

    // Formulario en página (MovimientoStock/Create, respaldo sin diálogo): <form data-ajuste-inline data-producto data-stock-actual>.
    document.querySelectorAll('form[data-ajuste-inline]').forEach((formulario) => {
        const texto = (nombre) => {
            const campo = formulario.elements.namedItem(nombre);
            if (!campo || campo.tagName !== 'SELECT') return campo ? campo.value : '';
            return campo.value && campo.selectedIndex >= 0 ? campo.options[campo.selectedIndex].text : '';
        };
        const actualizar = () => configurar(formulario, {
            producto: texto('ProductoId') && formulario.elements.namedItem('ProductoId').tagName === 'SELECT' ? texto('ProductoId') : formulario.dataset.producto,
            tipo: texto('Tipo'),
            cantidad: formulario.elements.namedItem('Cantidad').value,
            // Sin dato de stock, la confirmación omite el resultado: nunca se supone cero.
            actual: formulario.dataset.stockActual ? Number(formulario.dataset.stockActual) : null
        });
        formulario.addEventListener('input', actualizar);
        formulario.addEventListener('change', actualizar);
        actualizar();
    });

    return { configurar, resultante, numero };
})();

(() => {
    const dialogo = document.getElementById('modal-ajuste-stock');
    if (!dialogo) return;

    const form = document.getElementById('form-ajuste-stock');
    const cantidad = document.getElementById('ajuste-stock-cantidad');
    const queda = document.getElementById('ajuste-stock-queda');
    const volver = form.querySelector('[data-ajuste-volver]');
    // Sin producto fijo por la pantalla: buscador (solo activos, como el desplegable de antes) y producto elegido.
    const productoId = document.getElementById('ajuste-stock-producto');
    const buscar = document.getElementById('ajuste-stock-buscar');
    const estadoBusqueda = document.getElementById('ajuste-stock-buscar-estado');
    const resultados = dialogo.querySelector('[data-ajuste-resultados]');
    const buscador = dialogo.querySelector('[data-ajuste-buscador]');
    const elegido = dialogo.querySelector('[data-ajuste-elegido]');
    const cambiar = dialogo.querySelector('[data-ajuste-cambiar]');
    const BORRADOR = 'erp:ajuste-stock:borrador';
    const CAMPOS = ['ProductoId', 'Tipo', 'Cantidad', 'Motivo', 'Referencia'];
    const SIN_PRODUCTO = 'Elegí el producto: escribí el nombre o el código y tocá el producto en la lista.';

    const stockDeLaPantalla = () => (form.dataset.stockActual === '' ? null : Number(form.dataset.stockActual));
    let stockActual = stockDeLaPantalla();
    let producto = null;
    let espera = null;
    let pedido = 0;

    const panel = window.InvUI.panelFormulario(dialogo, {
        cierres: '[data-ajuste-stock-close]',
        alCerrar: () => {
            form.reset();
            stockActual = stockDeLaPantalla();
            if (productoId) soltar();
            mostrarError('');
            actualizar();
        }
    });

    const numero = window.InvAjusteStock.numero;

    function tipo() {
        const valor = form.elements.namedItem('Tipo').value;
        const opcion = form.querySelector('input[name="Tipo"]:checked');
        return { valor, texto: opcion ? opcion.closest('label').querySelector('.inv-opcion__titulo').textContent.trim() : valor };
    }

    function nombreProducto() {
        return dialogo.querySelector('[data-ajuste-producto-nombre]')?.textContent.trim() || '';
    }

    // En cuánto queda el stock, a la vista mientras se escribe (S-06). El servidor decide igual.
    function pintarQueda(t) {
        const nuevo = window.InvAjusteStock.resultante(t.valor, cantidad.value, stockActual);
        queda.classList.toggle('ajuste-queda--falta', nuevo !== null && nuevo < 0);
        if (nuevo === null) { queda.textContent = ''; return; }
        queda.textContent = nuevo < 0
            ? 'Quedaría en ' + numero(nuevo) + ': no hay stock suficiente.'
            : 'Queda en ' + numero(nuevo) + '.';
    }

    // La confirmación compartida lee data-inv-confirm al enviar: se mantiene al día con lo que está en el formulario.
    function actualizar() {
        const t = tipo();
        pintarQueda(t);
        window.InvAjusteStock.configurar(form, {
            producto: nombreProducto(), tipo: t.valor, tipoTexto: t.texto, cantidad: cantidad.value, actual: stockActual
        });
    }

    function mostrarError(texto) {
        const caja = dialogo.querySelector('[data-ajuste-error]');
        caja.textContent = texto;
        caja.hidden = !texto;
    }

    // ── Producto elegido o buscado ───────────────────────────────
    function elegir(datos, fijo) {
        producto = datos;
        productoId.value = String(datos.id);
        dialogo.querySelector('[data-ajuste-producto-nombre]').textContent = (datos.codigo ? datos.codigo + ' · ' : '') + datos.nombre;
        stockActual = datos.stock === undefined || datos.stock === null ? null : Number(datos.stock);
        dialogo.querySelector('[data-ajuste-stock-texto]').textContent = stockActual === null ? '—' : numero(stockActual);
        buscador.hidden = true;
        elegido.hidden = false;
        cambiar.hidden = !!fijo;
        buscar.setCustomValidity('');
        buscar.disabled = true;
        resultados.hidden = true;
        actualizar();
    }

    function soltar() {
        producto = null;
        productoId.value = '';
        stockActual = null;
        buscador.hidden = false;
        elegido.hidden = true;
        buscar.disabled = false;
        buscar.value = '';
        buscar.setCustomValidity(SIN_PRODUCTO);
        resultados.replaceChildren();
        resultados.hidden = true;
        estadoBusqueda.textContent = '';
    }

    function pintarResultados(lista) {
        resultados.replaceChildren();
        lista.forEach((p) => {
            const item = document.createElement('li');
            const boton = document.createElement('button');
            boton.type = 'button';
            boton.className = 'ajuste-resultados__item';
            const nombre = document.createElement('span');
            nombre.className = 'ajuste-resultados__nombre';
            nombre.textContent = p.nombre;
            const detalle = document.createElement('span');
            detalle.className = 'ajuste-resultados__detalle';
            detalle.textContent = (p.codigo || 'Sin código') + ' · stock ' + numero(p.stockActual);
            boton.append(nombre, detalle);
            boton.addEventListener('click', () => {
                elegir({ id: p.id, nombre: p.nombre, codigo: p.codigo, stock: p.stockActual });
                form.querySelector('input[name="Tipo"]:checked')?.focus();
            });
            item.append(boton);
            resultados.append(item);
        });
        resultados.hidden = !lista.length;
    }

    function buscarAhora() {
        const termino = buscar.value.trim();
        const este = ++pedido;
        if (termino.length < 2) {
            pintarResultados([]);
            estadoBusqueda.textContent = termino ? 'Escribí al menos 2 letras.' : '';
            return;
        }
        estadoBusqueda.textContent = 'Buscando…';
        fetch('/MovimientoStock/BuscarProductos?take=10&term=' + encodeURIComponent(termino), { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then((r) => { if (!r.ok) throw new Error(); return r.json(); })
            .then((lista) => {
                if (este !== pedido) return;
                pintarResultados(lista || []);
                estadoBusqueda.textContent = lista && lista.length
                    ? (lista.length === 1 ? '1 producto encontrado.' : lista.length + ' productos encontrados.') + ' Tocá el que corresponde.'
                    : 'No hay productos activos con «' + termino + '».';
            })
            .catch(() => {
                if (este !== pedido) return;
                pintarResultados([]);
                estadoBusqueda.textContent = 'No se pudo buscar. Probá de nuevo.';
            });
    }

    function cargarStock() {
        if (!producto) return Promise.resolve();
        const id = String(producto.id);
        return fetch('/MovimientoStock/GetProductoInfo/' + encodeURIComponent(id), { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then((r) => (r.ok ? r.json() : null))
            .then((info) => {
                if (!producto || String(producto.id) !== id || !info) return;
                const valor = info.stockActual ?? info.StockActual;
                if (valor === undefined || valor === null) return;
                stockActual = Number(valor);
                dialogo.querySelector('[data-ajuste-stock-texto]').textContent = numero(stockActual);
                actualizar();
            })
            .catch(() => { /* sin dato de stock la confirmación omite el resultado; el servidor valida igual */ });
    }

    if (productoId) {
        buscar.addEventListener('input', () => {
            clearTimeout(espera);
            espera = setTimeout(buscarAhora, 250);
        });
        // Enter busca ya; nunca envía el formulario sin producto elegido.
        buscar.addEventListener('keydown', (e) => {
            if (e.key !== 'Enter' || e.isComposing) return;
            e.preventDefault();
            clearTimeout(espera);
            buscarAhora();
        });
        cambiar.addEventListener('click', () => {
            soltar();
            actualizar();
            buscar.focus();
        });
        soltar();
    }

    // ── Apertura ─────────────────────────────────────────────────
    function abrir(datos) {
        // La vuelta es la pantalla de donde se abrió, con su filtro (en el Kardex y la ficha la fija el servidor).
        if (productoId && volver) volver.value = window.location.pathname + window.location.search;
        panel.abrir();
        if (productoId && datos) {
            elegir(datos, true);
            cargarStock();
        }
        actualizar();
        if (productoId && !datos) buscar.focus();
        else form.querySelector('input[name="Tipo"]:checked').focus();
    }

    window.InvAjusteStock.abrirPara = (datos) => abrir(datos);
    document.addEventListener('inventario:ajustar-stock', (e) => abrir(e.detail));
    document.addEventListener('click', (e) => {
        if (!(e.target instanceof Element)) return;
        if (e.target.closest('[data-ajuste-stock-open]')) { abrir(null); return; }
        const boton = e.target.closest('[data-ajuste-stock-producto]');
        if (!boton) return;
        const stock = boton.getAttribute('data-stock-actual');
        abrir({
            id: Number(boton.getAttribute('data-ajuste-stock-producto')),
            nombre: boton.getAttribute('data-producto-nombre') || '',
            codigo: boton.getAttribute('data-producto-codigo') || '',
            stock: stock === null || stock === '' ? null : Number(stock)
        });
    });
    form.addEventListener('input', actualizar);
    form.addEventListener('change', actualizar);

    // Se guarda recién cuando el envío sigue adelante (ya confirmado).
    form.addEventListener('submit', (e) => {
        if (e.defaultPrevented) return;
        const datos = { ruta: window.location.pathname, producto };
        CAMPOS.forEach((nombre) => { datos[nombre] = form.elements.namedItem(nombre)?.value ?? ''; });
        try { sessionStorage.setItem(BORRADOR, JSON.stringify(datos)); } catch (_) { /* sin almacenamiento: no se restaura */ }
    });

    actualizar();

    let borrador = null;
    try {
        borrador = JSON.parse(sessionStorage.getItem(BORRADOR) || 'null');
        sessionStorage.removeItem(BORRADOR);
    } catch (_) { borrador = null; }

    const errorServidor = dialogo.dataset.error;
    if (borrador && errorServidor && borrador.ruta === window.location.pathname) {
        abrir(productoId && borrador.producto ? borrador.producto : null);
        CAMPOS.forEach((nombre) => {
            const campo = form.elements.namedItem(nombre);
            if (campo && campo.type !== 'hidden') campo.value = borrador[nombre];
        });
        mostrarError(errorServidor);
        actualizar();
        cantidad.focus();
    }
})();
