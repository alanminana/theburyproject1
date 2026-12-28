/**
 * producto-ver-panel.js
 * Panel «Producto» en modo Ver (_ProductoVer.cshtml, rediseño de Inventario S-01). Un clic en el nombre de la fila
 * (a[data-prod-ver-id]) o en «Ver» lo abre sin salir de la lista; Ctrl, Shift, Meta o la rueda siguen el enlace a la
 * ficha. Los datos son los de Producto/GetJson con la lista del filtro, así el precio es el mismo que el de la fila; el
 * costo solo llega a quien edita (A-3). Los movimientos y los cambios de precio se piden al abrir su sección, y esas
 * secciones solo existen con su permiso (§9.0).
 */
(function () {
    'use strict';

    var dialogo = document.getElementById('modal-ver-producto');
    if (!dialogo || !window.InvUI) return;

    var actual = null;
    var urls = { ficha: '', kardex: '' };
    var pedido = 0;
    var cargadas = {};

    var panel = window.InvUI.panelFormulario(dialogo, {
        soloLectura: true,
        cierres: '[data-prod-ver-cerrar]',
        alCerrar: limpiar
    });

    function nodo(nombre) { return dialogo.querySelector('[data-prod-ver="' + nombre + '"]'); }
    function texto(nombre, valor) { var n = nodo(nombre); if (n) n.textContent = valor == null ? '' : String(valor); }
    function pesos(valor) { return window.TheBury.formatCurrency(Number(valor) || 0); }
    function numero(valor, decimales) {
        return Number(valor || 0).toLocaleString('es-AR', { minimumFractionDigits: decimales || 0, maximumFractionDigits: decimales || 2 });
    }
    function estado(selector, visible) { var n = dialogo.querySelector(selector); if (n) n.hidden = !visible; }

    // Lista de datos (dt/dd) con textContent: los textos vienen de la base y pueden traer cualquier cosa.
    function datos(nombre, filas) {
        var lista = nodo(nombre);
        if (!lista) return;
        lista.replaceChildren();
        filas.forEach(function (fila) {
            var grupo = document.createElement('div');
            grupo.className = 'inv-datos__fila';
            var dt = document.createElement('dt');
            dt.textContent = fila[0];
            var dd = document.createElement('dd');
            dd.textContent = fila[1];
            grupo.append(dt, dd);
            lista.append(grupo);
        });
    }

    function limpiar() {
        pedido++;
        actual = null;
        cargadas = {};
        dialogo.querySelectorAll('details[data-prod-ver-seccion]').forEach(function (d) { d.open = false; });
        estado('[data-prod-ver-contenido]', false);
        estado('[data-prod-ver-error]', false);
        estado('[data-prod-ver-cargando]', true);
    }

    function listaDelFiltro() {
        try { return new URLSearchParams(window.location.search).get('listaPrecioId') || ''; } catch (_) { return ''; }
    }

    function abrir(id, fila) {
        limpiar();
        var boton = fila && fila.querySelector('[data-row-actions-open]');
        urls.ficha = boton ? boton.getAttribute('data-inventario-url') || '' : '';
        urls.kardex = boton ? boton.getAttribute('data-kardex-url') || '' : '';
        texto('nombre', fila ? fila.getAttribute('data-producto-nombre') || 'Producto' : 'Producto');
        texto('subtitulo', '');
        panel.abrir();

        var este = pedido;
        var lista = listaDelFiltro();
        var url = '/Producto/GetJson/' + encodeURIComponent(id) + (/^\d+$/.test(lista) ? '?listaPrecioId=' + lista : '');
        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
            .then(function (data) {
                if (este !== pedido) return;
                actual = data;
                pintar(data);
            })
            .catch(function () {
                if (este !== pedido) return;
                estado('[data-prod-ver-cargando]', false);
                estado('[data-prod-ver-error]', true);
            });
    }

    function pintar(d) {
        texto('nombre', d.nombre);
        var categoria = [d.categoriaNombre, d.subcategoriaNombre].filter(Boolean).join(' › ');
        var marca = [d.marcaNombre, d.submarcaNombre].filter(Boolean).join(' › ');
        texto('subtitulo', [d.codigo || 'Sin código', categoria, marca, d.activo ? 'Activo' : 'Inactivo',
            d.requiereNumeroSerie ? 'Con número de serie' : null].filter(Boolean).join(' · '));

        texto('precio', pesos(d.precioActual));
        var origen = d.tienePrecioLista && d.listaPrecioActualNombre
            ? 'precio de la lista «' + d.listaPrecioActualNombre + '»'
            : 'precio base';
        if (!d.tienePrecioLista && d.precioVentaUsd != null) origen += ' · ' + window.TheBury.formatUsd(d.precioVentaUsd);
        texto('precio-origen', origen);

        var stock = Number(d.stockActual) || 0;
        var minimo = Number(d.stockMinimo) || 0;
        texto('stock', stock <= 0 ? 'Agotado' : numero(stock) + (stock === 1 ? ' disponible' : ' disponibles'));
        texto('stock-minimo', 'mínimo ' + numero(minimo) + (stock > 0 && stock <= minimo ? ' · stock bajo' : ''));
        texto('margen', d.tieneCosto && d.margenPorcentaje != null ? numero(d.margenPorcentaje, 1) + ' %' : 'Sin costo');
        texto('comision', numero(d.comisionPorcentaje, 2) + ' %');

        var caracteristicas = d.caracteristicas || [];
        texto('descripcion', d.descripcion || 'Sin descripción.');
        datos('caracteristicas', caracteristicas.map(function (c) { return [c.nombre, c.valor]; }));
        texto('resumen-datos', caracteristicas.length === 1 ? '1 característica' : caracteristicas.length + ' características');

        if (d.veCosto) {
            var gastos = (Number(d.costoEnvio) || 0) + (Number(d.percepcionesCompra) || 0) + (Number(d.otrosCostosCompra) || 0);
            var real = Number(d.precioCompra) || 0;
            texto('resumen-costo', real > 0 ? 'Costo real ' + pesos(real) : 'Sin costo');
            datos('costos', [
                ['Compra con IVA', real > 0 ? pesos(Math.max(0, real - gastos)) : 'Sin costo'],
                ['Envío', pesos(d.costoEnvio)],
                ['Percepciones', pesos(d.percepcionesCompra)],
                ['Otros costos', pesos(d.otrosCostosCompra)],
                ['Costo real', real > 0 ? pesos(real) : 'Sin costo']
            ]);
        }

        pintarCuotas(d);

        var ficha = nodo('ficha');
        if (ficha) {
            ficha.hidden = !urls.ficha;
            ficha.setAttribute('href', urls.ficha || '#');
        }
        var kardex = nodo('kardex');
        if (kardex) {
            kardex.hidden = !urls.kardex;
            kardex.setAttribute('href', urls.kardex || '#');
        }

        estado('[data-prod-ver-cargando]', false);
        estado('[data-prod-ver-contenido]', true);
    }

    function pintarCuotas(d) {
        var credito = d.creditoPersonal || {};
        var tarjeta = d.maxCuotasSinInteresPermitidas
            ? 'Hasta ' + d.maxCuotasSinInteresPermitidas + ' cuotas'
            : 'El máximo de la tarjeta';
        var modo;
        if (credito.modo === 'NoDisponible') modo = 'No se vende con crédito personal';
        else if (credito.modo === 'ConfiguracionPropia') {
            var activas = (credito.cuotas || []).filter(function (c) { return c.activo; })
                .map(function (c) { return c.cantidadCuotas; });
            modo = activas.length ? 'Planes propios: ' + activas.join(', ') + ' cuotas' : 'Planes propios (sin cuotas activas: vale el plan global)';
        } else modo = 'Como el resto (planes de Configuración de Pagos)';
        var filas = [['Cuotas sin interés con tarjeta', tarjeta], ['Crédito personal', modo]];
        if (credito.maxCuotasCredito && credito.modo !== 'NoDisponible') filas.push(['Máximo de cuotas del crédito personal', String(credito.maxCuotasCredito)]);
        datos('cuotas', filas);
        texto('resumen-cuotas', credito.modo === 'NoDisponible' ? 'Sin crédito personal' : tarjeta);
    }

    // ── Secciones que se piden al abrirlas ────────────────────────
    function cargarMovimientos() {
        var cuerpo = nodo('movimientos');
        var tabla = nodo('movimientos-tabla');
        var este = pedido;
        texto('movimientos-estado', 'Cargando los movimientos…');
        tabla.hidden = true;
        fetch('/MovimientoStock/ListJson?productoId=' + encodeURIComponent(actual.id), { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
            .then(function (data) {
                if (este !== pedido) return;
                var items = (data.items || []).slice(0, 5);
                cuerpo.replaceChildren();
                items.forEach(function (m) {
                    var fila = document.createElement('tr');
                    var fecha = document.createElement('th');
                    fecha.scope = 'row';
                    fecha.textContent = m.fecha + ' ' + (m.hora || '').slice(0, 5);
                    var tipo = document.createElement('td');
                    tipo.setAttribute('data-label', 'Movimiento');
                    var nombre = document.createElement('span');
                    nombre.textContent = m.tipoNombre || m.tipo;
                    var motivo = document.createElement('p');
                    motivo.className = 'inv-ayuda-texto';
                    motivo.textContent = m.motivo || m.referenciaLegible || '';
                    tipo.append(nombre, motivo);
                    var cantidad = document.createElement('td');
                    cantidad.className = 'inv-col-num';
                    cantidad.setAttribute('data-label', 'Cantidad');
                    var signo = m.tipo === 'Entrada' ? '+' : m.tipo === 'Salida' ? '−' : '= ';
                    cantidad.textContent = signo + numero(Math.abs(Number(m.cantidad) || 0));
                    var queda = document.createElement('td');
                    queda.className = 'inv-col-num';
                    queda.setAttribute('data-label', 'Quedó en');
                    queda.textContent = numero(m.stockNuevo);
                    fila.append(fecha, tipo, cantidad, queda);
                    cuerpo.append(fila);
                });
                tabla.hidden = !items.length;
                texto('movimientos-estado', items.length
                    ? (data.total > items.length ? 'Los ' + items.length + ' más recientes de ' + data.total + '.' : '')
                    : 'Este producto todavía no tiene movimientos de stock.');
            })
            .catch(function () {
                if (este !== pedido) return;
                texto('movimientos-estado', 'No se pudieron cargar los movimientos.');
            });
    }

    function cargarPrecios() {
        if (typeof HistorialPrecioModal === 'undefined') return;
        HistorialPrecioModal.cargar(actual.id, { revertir: dialogo.getAttribute('data-revertir') === 'true' });
    }

    dialogo.addEventListener('toggle', function (e) {
        var seccion = e.target;
        if (!seccion.matches || !seccion.matches('details[data-prod-ver-seccion]') || !seccion.open || !actual) return;
        var nombre = seccion.getAttribute('data-prod-ver-seccion');
        if (cargadas[nombre]) return;
        cargadas[nombre] = true;
        if (nombre === 'movimientos') cargarMovimientos();
        if (nombre === 'precios') cargarPrecios();
    }, true);

    // ── Acciones del panel ────────────────────────────────────────
    // Editar y Cambiar precio abren el formulario de edición (producto-editar-modal.js escucha [data-prod-edit-id] en el
    // documento): el panel se cierra antes, en su propio clic, y el evento sigue hasta el documento. El atributo vive solo
    // durante ese clic (cerrar limpia el panel en el acto: si lo quitara ahí, el clic llegaría al documento sin él).
    dialogo.addEventListener('click', function (e) {
        var boton = e.target.closest('[data-prod-ver-accion]');
        if (!boton || !actual) return;
        var accion = boton.getAttribute('data-prod-ver-accion');
        var producto = { id: actual.id, nombre: actual.nombre, codigo: actual.codigo, stock: actual.stockActual };
        if (accion === 'editar' || accion === 'precio') {
            boton.setAttribute('data-prod-edit-id', String(actual.id));
            if (accion === 'precio') boton.setAttribute('data-prod-edit-foco', 'precio');
            panel.cerrar();
            setTimeout(function () {
                boton.removeAttribute('data-prod-edit-id');
                boton.removeAttribute('data-prod-edit-foco');
            });
            return;
        }
        if (accion === 'stock') {
            panel.cerrar();
            document.dispatchEvent(new CustomEvent('inventario:ajustar-stock', { detail: producto }));
        }
    });

    // Un cambio de precio revertido desde el panel cambia el precio de la fila y el del panel.
    document.addEventListener('inventario:precio-revertido', function () {
        if (window.InvProductos) window.InvProductos.refrescar();
        if (!actual || !dialogo.open) return;
        var este = pedido;
        var lista = listaDelFiltro();
        fetch('/Producto/GetJson/' + encodeURIComponent(actual.id) + (/^\d+$/.test(lista) ? '?listaPrecioId=' + lista : ''),
            { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) { if (data && este === pedido) { actual = data; pintar(data); } })
            .catch(function () { /* el precio de la lista ya se refrescó */ });
    });

    // ── Apertura desde la fila ────────────────────────────────────
    document.addEventListener('click', function (e) {
        var disparador = e.target.closest('[data-prod-ver-id]');
        if (!disparador || dialogo.contains(disparador)) return;
        // El nombre es un enlace a la ficha: con una tecla o la rueda se abre la ficha, como cualquier enlace.
        if (disparador.tagName === 'A' && (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey)) return;
        e.preventDefault();
        abrir(disparador.getAttribute('data-prod-ver-id'), disparador.closest('tr'));
    });
})();
