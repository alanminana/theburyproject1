// precio-aumento-modal.js — «Aumentar precios» (_ProductoPaneles.cshtml, rediseño de Inventario S-10).
// Dos pasos: «Qué y cuánto» y «Revisá», y después el resultado con «Deshacer». El alcance parte de lo seleccionado o, si
// no, de lo filtrado; sin ninguno de los dos no queda nada marcado (antes arrancaba en «Todos los productos»). La vista
// previa y el cálculo son del servidor (SimularCambioPrecios); el cambio directo lleva la cantidad que mostró la vista
// previa (B-1). Con listas de precios el servidor arma un lote con aprobación, como siempre.
const PrecioModal = (() => {
    'use strict';

    const catalogoModule = typeof CatalogoModule !== 'undefined' ? CatalogoModule : null;
    let currentStep = 1;
    let simulationResult = null;
    let selectedProductIds = [];
    let filteredProductIds = [];
    let ultimoEventoId = null;

    const $ = (id) => document.getElementById(id);
    const modal = () => $('modal-aumento-precios');

    function dispatchScrollRefresh() {
        if (catalogoModule && typeof catalogoModule.requestScrollRefresh === 'function') {
            catalogoModule.requestScrollRefresh();
            return;
        }
        document.dispatchEvent(new CustomEvent('catalogo:refresh-scroll'));
    }

    // ─── Abrir y cerrar ────────────────────────────────────────
    var _panel = null;
    function panel() {
        if (!_panel) {
            _panel = window.InvUI.panelFormulario(modal(), { cierres: '[data-catalogo-modal-close="precio"]' });
        }
        return _panel;
    }

    function abrirCon(ids) {
        reset();
        prepararAlcances(ids);
        panel().abrir();
        dispatchScrollRefresh();
        var titulo = $('modal-aumento-precios-title');
        titulo.setAttribute('tabindex', '-1');
        titulo.focus();
    }

    function open() { abrirCon(readCurrentSelection()); }
    function openWithSelection(ids) { abrirCon(ids); }
    function close() { panel().cerrar(); }

    function reset() {
        simulationResult = null;
        ultimoEventoId = null;
        hideError();
        document.querySelectorAll('input[name="precio-scope"]').forEach(function (r) { r.checked = false; });
        $('precio-categoria-id').value = '';
        $('precio-marca-id').value = '';
        $('precio-motivo').selectedIndex = 0;
        document.querySelectorAll('input[name="precio-tipo"]').forEach(function (r) { r.checked = r.value === 'porcentaje'; });
        document.querySelectorAll('input[name="precio-redondeo"]').forEach(function (r) { r.checked = r.value === 'none'; });
        $('precio-valor').value = '';
        pintarTipo();
        $('precio-preview-tbody').replaceChildren();
        $('precio-preview-more').hidden = true;
        $('precio-preview-tabla').hidden = true;
        $('precio-preview-loading').hidden = true;
        restaurarBotonAplicar();
        showStep(1);
    }

    // ─── Pasos ─────────────────────────────────────────────────
    // 1 = Qué y cuánto, 2 = Revisá, 3 = resultado (sin indicador propio).
    function showStep(step) {
        currentStep = step;
        $('precio-step-1').hidden = step !== 1;
        $('precio-step-2').hidden = step !== 2;
        $('precio-step-resultado').hidden = step !== 3;
        modal().querySelectorAll('[data-aum-paso]').forEach(function (li) {
            var n = Number(li.getAttribute('data-aum-paso'));
            // En el resultado los dos pasos quedan hechos y ninguno es el actual.
            if (n === step) li.setAttribute('aria-current', 'step');
            else li.removeAttribute('aria-current');
            li.classList.toggle('aum-pasos__hecho', n < step);
        });
        $('precio-btn-back').hidden = step !== 2;
        $('precio-btn-cancelar').hidden = step === 3;
        $('precio-btn-next').hidden = step !== 1;
        $('precio-btn-apply').hidden = step !== 2;
        $('precio-btn-deshacer').hidden = !(step === 3 && ultimoEventoId && modal().getAttribute('data-deshacer') === 'true');
        $('precio-btn-cerrar').hidden = step !== 3;
        dispatchScrollRefresh();
    }

    function nextStep() {
        hideError();
        if (currentStep !== 1 || !validar()) return;
        showStep(2);
        loadPreview();
    }

    function prevStep() {
        hideError();
        if (currentStep === 2) showStep(1);
    }

    // ─── Alcance ───────────────────────────────────────────────
    function getScope() {
        var checked = document.querySelector('input[name="precio-scope"]:checked');
        return checked ? checked.value : '';
    }

    function getProductSelectionApi() {
        return catalogoModule && typeof catalogoModule.getProductSelectionApi === 'function'
            ? catalogoModule.getProductSelectionApi()
            : null;
    }

    function readCurrentSelection() {
        var selectionApi = getProductSelectionApi();
        return selectionApi && typeof selectionApi.getIds === 'function' ? selectionApi.getIds() : [];
    }

    // La lista está filtrada si la dirección trae búsqueda o filtros (no cuentan el orden, la página ni la lista de precios).
    function hayFiltro() {
        var p;
        try { p = new URLSearchParams(window.location.search); } catch (_) { return false; }
        return ['searchTerm', 'categoriaId', 'marcaId', 'stockBajo', 'agotados', 'estado'].some(function (k) { return !!p.get(k); });
    }

    function idsFiltrados() {
        var region = $('productos-resultados');
        return region ? (region.dataset.idsFiltrados || '').split(',').filter(Boolean).map(Number) : [];
    }

    function prepararAlcances(ids) {
        selectedProductIds = Array.isArray(ids) ? ids.slice() : [];
        filteredProductIds = hayFiltro() ? idsFiltrados() : [];

        var sel = $('precio-scope-seleccionados');
        sel.hidden = selectedProductIds.length === 0;
        $('precio-scope-sel-count').textContent = selectedProductIds.length;
        var fil = $('precio-scope-filtrados');
        fil.hidden = filteredProductIds.length === 0;
        $('precio-scope-filtrados-count').textContent = filteredProductIds.length;

        var inicial = selectedProductIds.length ? 'seleccionados' : (filteredProductIds.length ? 'filtrados' : '');
        document.querySelectorAll('input[name="precio-scope"]').forEach(function (r) { r.checked = !!inicial && r.value === inicial; });
        pintarAlcance();
    }

    function pintarAlcance() {
        var scope = getScope();
        $('precio-cat-select-wrapper').hidden = scope !== 'categoria';
        $('precio-marca-select-wrapper').hidden = scope !== 'marca';
    }

    function describeScope() {
        var scope = getScope();
        if (scope === 'seleccionados') return 'Los ' + selectedProductIds.length + ' seleccionados';
        if (scope === 'filtrados') return 'Los ' + filteredProductIds.length + ' de la lista filtrada';
        if (scope === 'categoria') {
            var c = $('precio-categoria-id');
            return 'Categoría: ' + (c.selectedIndex > 0 ? c.options[c.selectedIndex].text : '—');
        }
        if (scope === 'marca') {
            var m = $('precio-marca-id');
            return 'Marca: ' + (m.selectedIndex > 0 ? m.options[m.selectedIndex].text : '—');
        }
        return 'Todo el catálogo';
    }

    // ─── Cuánto ────────────────────────────────────────────────
    function tipoCambio() {
        var checked = document.querySelector('input[name="precio-tipo"]:checked');
        return checked ? checked.value : 'porcentaje';
    }

    // Porcentaje: «8 %», con el signo después. Monto: «$ 500», con el signo antes.
    function pintarTipo() {
        var porcentaje = tipoCambio() === 'porcentaje';
        var envoltorio = modal().querySelector('[data-aum-monto]');
        var campo = $('precio-valor');
        envoltorio.classList.toggle('inv-monto--sufijo', porcentaje);
        campo.classList.toggle('inv-control--sufijo', porcentaje);
        campo.classList.toggle('inv-control--prefijo', !porcentaje);
        $('precio-valor-prefix').textContent = porcentaje ? '%' : '$';
        $('precio-valor-ayuda').textContent = porcentaje
            ? 'Por ejemplo, 8 para subir un 8 %.'
            : 'Se suma ese importe al precio de cada producto.';
    }

    function getRedondeo() {
        var checked = document.querySelector('input[name="precio-redondeo"]:checked');
        return checked ? checked.value : 'none';
    }

    function applyRounding(price, mode) {
        if (mode === 'entero') return Math.round(price);
        if (mode === '99') return Math.floor(price) + 0.99;
        return price;
    }

    // ─── Validación ────────────────────────────────────────────
    function validar() {
        var scope = getScope();
        if (!scope) { showError('Elegí a qué productos aplicar el aumento.', modal().querySelector('input[name="precio-scope"]:not([hidden] *)')); return false; }
        if (scope === 'categoria' && !$('precio-categoria-id').value) { showError('Elegí la categoría.', $('precio-categoria-id')); return false; }
        if (scope === 'marca' && !$('precio-marca-id').value) { showError('Elegí la marca.', $('precio-marca-id')); return false; }
        var valor = parseFloat($('precio-valor').value);
        if (!valor || valor <= 0) { showError('Escribí cuánto aumentar: un número mayor que cero.', $('precio-valor')); return false; }
        return true;
    }

    function showError(msg, campo) {
        $('precio-modal-validation-text').textContent = msg;
        $('precio-modal-validation-summary').hidden = false;
        if (campo) campo.focus();
    }

    function hideError() {
        $('precio-modal-validation-summary').hidden = true;
    }

    // ─── Vista previa ──────────────────────────────────────────
    function token() {
        var t = document.querySelector('input[name="__RequestVerificationToken"]');
        return t ? t.value : '';
    }

    function solicitudSimulacion() {
        var scope = getScope();
        var solicitud = {
            nombre: $('precio-motivo').value + ' - ' + new Date().toLocaleDateString('es-AR'),
            tipoCambio: tipoCambio() === 'porcentaje' ? 'Porcentaje' : 'MontoFijo',
            valor: parseFloat($('precio-valor').value),
            listasIds: [],
            categoriasIds: [],
            marcasIds: [],
            productosIds: [],
            redondeo: getRedondeo()
        };
        if (scope === 'seleccionados') solicitud.productosIds = selectedProductIds.slice();
        else if (scope === 'filtrados') solicitud.productosIds = filteredProductIds.slice();
        else if (scope === 'categoria') solicitud.categoriasIds = [parseInt($('precio-categoria-id').value, 10)];
        else if (scope === 'marca') solicitud.marcasIds = [parseInt($('precio-marca-id').value, 10)];
        // «todos»: listas vacías = todo el catálogo activo.
        return solicitud;
    }

    function loadPreview() {
        $('precio-preview-tbody').replaceChildren();
        $('precio-preview-tabla').hidden = true;
        $('precio-preview-more').hidden = true;
        $('precio-preview-aviso-lista').hidden = true;
        $('precio-preview-summary').textContent = '';
        $('precio-preview-detail').textContent = '';
        $('precio-preview-loading').hidden = false;
        $('precio-btn-apply').disabled = true;

        fetch('/Catalogo/SimularCambioPrecios', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
            body: JSON.stringify(solicitudSimulacion())
        })
            .then(function (res) {
                if (!res.ok) return res.json().then(function (e) { throw new Error(e.error || 'No se pudo calcular la vista previa.'); });
                return res.json();
            })
            .then(function (data) {
                simulationResult = data;
                $('precio-preview-loading').hidden = true;
                renderPreview(data);
                var total = Array.isArray(data.filas) ? data.filas.length : 0;
                $('precio-btn-apply').disabled = total === 0;
                modal().querySelector('[data-aum-aplicar-texto]').textContent =
                    total === 1 ? 'Aplicar a 1 producto' : 'Aplicar a ' + total + ' productos';
                if (!total) showError('No hay productos para aumentar con lo que elegiste. Volvé y elegí otros.');
            })
            .catch(function (err) {
                $('precio-preview-loading').hidden = true;
                showError(err.message || 'No se pudo calcular la vista previa.');
            });
    }

    function tienePrecioDeLista(fila) {
        return fila.precioListaVigente !== null && fila.precioListaVigente !== undefined;
    }

    function celda(clase, rotulo, texto) {
        var td = document.createElement('td');
        if (clase) td.className = clase;
        td.setAttribute('data-label', rotulo);
        td.textContent = texto;
        return td;
    }

    function renderPreview(data) {
        var filas = data.filas || [];
        // En modo precio base el servidor ya devuelve el precio redondeado: no se redondea dos veces.
        var redondeoVal = data.esPrecioBase ? 'none' : getRedondeo();
        var cuanto = tipoCambio() === 'porcentaje' ? formatNumber(data.valor) + ' %' : pesos(data.valor) + ' por producto';

        $('precio-preview-summary').textContent = filas.length === 1 ? 'Cambia el precio de 1 producto.' : 'Cambia el precio de ' + filas.length + ' productos.';
        $('precio-preview-detail').textContent = describeScope() + ' · sube ' + cuanto + ' · ' + $('precio-motivo').value;

        avisarPreciosDeLista(filas);

        var tbody = $('precio-preview-tbody');
        var maxRows = 50;
        filas.slice(0, maxRows).forEach(function (fila) {
            var nuevo = applyRounding(fila.precioNuevo, redondeoVal);
            var tr = document.createElement('tr');
            var producto = document.createElement('th');
            producto.scope = 'row';
            var nombre = document.createElement('span');
            nombre.textContent = fila.nombre;
            var codigo = document.createElement('p');
            codigo.className = 'inv-ayuda-texto';
            codigo.textContent = fila.codigo || '';
            producto.append(nombre, codigo);
            if (tienePrecioDeLista(fila)) {
                var nota = document.createElement('p');
                nota.className = 'inv-ayuda-texto inv-text-danger';
                nota.setAttribute('data-precio-sigue-en-lista', '');
                nota.textContent = 'Se sigue cobrando ' + pesos(fila.precioListaVigente) + ' (lista «' + (fila.listaVigenteNombre || '') + '»)';
                producto.append(nota);
            }
            var diferencia = nuevo - fila.precioActual;
            tr.append(producto,
                celda('inv-col-num', 'Hoy', pesos(fila.precioActual)),
                celda('inv-col-num', 'Sube', (diferencia >= 0 ? '+ ' : '− ') + pesos(Math.abs(diferencia))),
                celda('inv-col-num inv-importe', 'Queda en', pesos(nuevo)));
            tbody.append(tr);
        });
        $('precio-preview-tabla').hidden = filas.length === 0;
        var mas = $('precio-preview-more');
        mas.hidden = filas.length <= maxRows;
        mas.textContent = filas.length > maxRows ? 'Y ' + (filas.length - maxRows) + ' productos más, con el mismo aumento.' : '';
        dispatchScrollRefresh();
    }

    // Cambiar el precio base no mueve el precio de venta de un producto con precio en la lista predeterminada.
    function avisarPreciosDeLista(filas) {
        var conLista = filas.filter(tienePrecioDeLista);
        $('precio-preview-aviso-lista').hidden = conLista.length === 0;
        if (!conLista.length) return;
        $('precio-preview-aviso-lista-texto').textContent =
            conLista.length + ' de ' + filas.length + (filas.length === 1 ? ' producto' : ' productos') +
            (conLista.length === 1 ? ' tiene' : ' tienen') + ' precio fijado en la lista «' + (conLista[0].listaVigenteNombre || '') +
            '»: Venta y Cotización van a seguir cobrando ese precio.';
    }

    // ─── Aplicar ───────────────────────────────────────────────
    function apply() {
        var esPrecioBase = !!(simulationResult && simulationResult.esPrecioBase);
        if (!simulationResult || (!esPrecioBase && !simulationResult.batchId)
            || (esPrecioBase && !(simulationResult.filas && simulationResult.filas.length))) {
            showError('No hay vista previa para aplicar. Volvé y calculala otra vez.');
            return;
        }
        hideError();
        window.InvUI.confirmar(resumenParaConfirmar(simulationResult)).then(function (respuesta) {
            if (respuesta.ok) ejecutarCambio(esPrecioBase);
        });
    }

    // Todo lo que la confirmación muestra sale de la misma vista previa que se va a aplicar.
    function resumenParaConfirmar(data) {
        var filas = data.filas || [];
        var total = filas.length;
        var redondeoVal = data.esPrecioBase ? 'none' : getRedondeo();
        var textoRedondeo = { entero: 'Sin decimales', '99': 'Terminado en ,99' }[getRedondeo()] || 'Sin redondeo';
        var conLista = filas.filter(tienePrecioDeLista).length;
        var selectionApi = getProductSelectionApi();
        var ocultos = getScope() === 'seleccionados' && selectionApi && typeof selectionApi.getHiddenCount === 'function'
            ? selectionApi.getHiddenCount() : 0;
        var cantidad = total === 1 ? '1 producto' : total + ' productos';

        return {
            titulo: total === 1 ? '¿Cambiar el precio de 1 producto?' : '¿Cambiar el precio de ' + total + ' productos?',
            datos: [
                ['Productos', describeScope()],
                ['Aumento', tipoCambio() === 'porcentaje' ? formatNumber(data.valor) + ' %' : pesos(data.valor) + ' por producto'],
                ['Redondeo', textoRedondeo],
                ['Motivo', $('precio-motivo').value]
            ],
            elementos: filas.map(function (f) {
                return f.nombre + ': ' + pesos(f.precioActual) + ' → ' + pesos(applyRounding(f.precioNuevo, redondeoVal));
            }),
            avisos: [
                ocultos > 0 ? (ocultos === 1 ? '1 de los seleccionados está oculto' : ocultos + ' de los seleccionados están ocultos') +
                    ' por la búsqueda actual y también se modifica.' : '',
                conLista > 0 ? conLista + ' de ' + total + (conLista === 1 ? ' tiene' : ' tienen') + ' precio fijado en una lista: Venta y Cotización van a seguir cobrando ese precio.' : ''
            ],
            consecuencias: [
                (data.esPrecioBase ? 'El precio base de ' : 'El precio de ') + cantidad + ' cambia de inmediato.',
                'Si te equivocaste, lo podés deshacer al terminar o desde los cambios de precio del producto.'
            ],
            etiquetaConfirmar: total === 1 ? 'Cambiar 1 precio' : 'Cambiar ' + total + ' precios',
            tono: 'primario'
        };
    }

    function restaurarBotonAplicar() {
        var boton = $('precio-btn-apply');
        boton.disabled = false;
        boton.removeAttribute('aria-busy');
        modal().querySelector('[data-aum-aplicar-texto]').textContent = 'Aplicar';
    }

    function ejecutarCambio(esPrecioBase) {
        var boton = $('precio-btn-apply');
        boton.disabled = true;
        boton.setAttribute('aria-busy', 'true');
        modal().querySelector('[data-aum-aplicar-texto]').textContent = 'Aplicando…';

        var url;
        var solicitud;
        if (esPrecioBase) {
            // Precio base (sin listas): se aplica exactamente a los productos de la vista previa,
            // con el mismo cálculo y redondeo, vía el cambio directo (historial + reversible).
            url = '/Catalogo/AplicarCambioPrecioDirecto';
            solicitud = {
                alcance: 'seleccionados',
                valorPorcentaje: simulationResult.valor,
                productoIdsText: simulationResult.filas.map(function (f) { return f.productoId; }).join(','),
                // Cantidad que mostró la vista previa: si al aplicar el alcance ya no es ese, el servidor lo rechaza (B-1).
                cantidadEsperada: simulationResult.filas.length,
                tipoCambio: tipoCambio() === 'porcentaje' ? 'porcentaje' : 'montofijo',
                redondeo: getRedondeo(),
                motivo: $('precio-motivo').value + ' - ' + describeScope()
            };
        } else {
            url = '/Catalogo/AplicarCambioPrecios';
            solicitud = { batchId: simulationResult.batchId, rowVersion: simulationResult.rowVersion || '' };
        }

        fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
            body: JSON.stringify(solicitud)
        })
            .then(function (res) {
                if (!res.ok) return res.json().then(function (e) { throw new Error(e.error || 'No se pudo aplicar el aumento.'); });
                return res.json();
            })
            .then(function (data) {
                if (!data.exitoso) {
                    restaurarBotonAplicar();
                    showError(data.mensaje || 'No se pudo aplicar el aumento.');
                    return;
                }
                // La lista se actualiza sola (antes pedía «refrescá los filtros»).
                if (window.InvProductos && typeof window.InvProductos.refrescar === 'function') window.InvProductos.refrescar();
                mostrarResultado(data);
            })
            .catch(function (err) {
                restaurarBotonAplicar();
                showError(err.message || 'No se pudo aplicar el aumento.');
            });
    }

    // El resultado queda a la vista, con «Deshacer», hasta que se cierra el panel (un aviso que se va solo no alcanza).
    function mostrarResultado(data) {
        ultimoEventoId = data.cambioPrecioEventoId || null;
        var n = data.productosActualizados;
        $('precio-resultado-texto').textContent = data.mensaje || (n === 1 ? '1 precio cambiado.' : n + ' precios cambiados.');
        $('precio-resultado-detalle').textContent = ultimoEventoId
            ? 'La lista ya muestra los precios nuevos. Si te equivocaste, tocá «Deshacer».'
            : 'La lista ya muestra los precios nuevos.';
        var advertencias = (data.advertencias || []).filter(Boolean);
        var caja = $('precio-resultado-advertencias');
        caja.replaceChildren();
        advertencias.forEach(function (texto) {
            var p = document.createElement('p');
            p.textContent = texto;
            caja.append(p);
        });
        caja.hidden = advertencias.length === 0;
        panel().sinCambios();
        showStep(3);
        $('precio-btn-cerrar').focus();
    }

    function deshacer() {
        if (!ultimoEventoId) return;
        var eventoId = ultimoEventoId;
        window.InvUI.confirmar({
            titulo: '¿Deshacer el aumento?',
            datos: [['Productos', describeScope()]],
            consecuencias: [
                'Los productos vuelven al precio que tenían antes de este aumento.',
                'Si alguno cambió de precio después, no se deshace ninguno.'
            ],
            etiquetaConfirmar: 'Deshacer el aumento',
            tono: 'primario'
        }).then(function (r) {
            if (!r.ok) return;
            var cuerpo = new URLSearchParams();
            cuerpo.append('eventoId', eventoId);
            cuerpo.append('__RequestVerificationToken', token());
            fetch('/Catalogo/RevertirCambioPrecioApi', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: cuerpo.toString()
            })
                .then(function (res) { return res.json(); })
                .then(function (data) {
                    if (!data.success) { showError(data.mensaje || 'No se pudo deshacer el aumento.'); return; }
                    ultimoEventoId = null;
                    hideError();
                    if (window.InvProductos && typeof window.InvProductos.refrescar === 'function') window.InvProductos.refrescar();
                    $('precio-resultado-texto').textContent = data.mensaje || 'Se volvió a los precios anteriores.';
                    $('precio-resultado-detalle').textContent = 'La lista ya muestra los precios de antes.';
                    $('precio-resultado-advertencias').hidden = true;
                    showStep(3);
                    $('precio-btn-cerrar').focus();
                })
                .catch(function () { showError('Error de conexión al deshacer. Probá de nuevo.'); });
        });
    }

    // ─── Formato ───────────────────────────────────────────────
    function pesos(val) { return window.TheBury.formatCurrency(Number(val) || 0); }
    function formatNumber(val) { return Number(val).toLocaleString('es-AR', { maximumFractionDigits: 2 }); }

    // ─── Eventos ───────────────────────────────────────────────
    document.addEventListener('DOMContentLoaded', function () {
        if (!modal()) return;
        document.querySelectorAll('input[name="precio-scope"]').forEach(function (r) { r.addEventListener('change', pintarAlcance); });
        document.querySelectorAll('input[name="precio-tipo"]').forEach(function (r) { r.addEventListener('change', pintarTipo); });
        $('precio-btn-deshacer').addEventListener('click', deshacer);
        panel();
    });

    return { open: open, openWithSelection: openWithSelection, close: close, nextStep: nextStep, prevStep: prevStep, apply: apply };
})();

if (typeof CatalogoModule !== 'undefined' && typeof CatalogoModule.registerModalApi === 'function') {
    CatalogoModule.registerModalApi('precio', PrecioModal);
}
