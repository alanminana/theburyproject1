(function () {
    function toNumber(el) {
        if (!el) return 0;
        var raw = String(el.value || '').replace(',', '.');
        var value = parseFloat(raw);
        return Number.isFinite(value) ? value : 0;
    }

    // Los importes calculados son solo lectura (nadie los vuelve a parsear): se muestran como en el resto
    // del ERP (miles con punto, decimales con coma). Los hidden que viaja al servidor usan setHidden.
    function setMoney(id, value) {
        var el = document.getElementById(id);
        if (el) el.value = (Number.isFinite(value) ? value : 0).toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function setHidden(id, value) {
        var el = document.getElementById(id);
        if (el) el.value = (Number.isFinite(value) ? value : 0).toFixed(2);
    }

    // Regla comercial: costo real (compra con IVA + gastos) + ganancia = precio final
    // de venta con IVA incluido. El IVA de venta solo se desglosa (neto = final / factor,
    // IVA = final - neto); nunca se vuelve a sumar al precio final.
    function bindPrecioProducto(cfg) {
        var compraConIva = document.getElementById(cfg.compraConIva);
        var ivaCompraPct = document.getElementById(cfg.ivaCompraPct);
        var envio = document.getElementById(cfg.envio);
        var percepciones = document.getElementById(cfg.percepciones);
        var otros = document.getElementById(cfg.otros);
        var margenPct = document.getElementById(cfg.margenPct);
        var montoGanancia = document.getElementById(cfg.montoGanancia);
        var precioFinal = document.getElementById(cfg.precioFinal);
        var alicuotaVenta = document.getElementById(cfg.alicuotaVenta);
        var ivaVentaHidden = document.getElementById(cfg.ivaVentaHidden);

        if (!compraConIva || !precioFinal) return;

        // Alícuota general del sistema: valor inicial del hidden (fallback interno).
        var ivaGeneral = toNumber(ivaVentaHidden) || 21;

        function ivaVentaPercent() {
            var selected = alicuotaVenta?.selectedOptions?.[0];
            var pct = selected ? parseFloat(String(selected.dataset.porcentaje || '').replace(',', '.')) : NaN;
            return Number.isFinite(pct) ? pct : ivaGeneral;
        }

        function syncIvaHidden() {
            if (ivaVentaHidden) ivaVentaHidden.value = String(ivaVentaPercent());
        }

        function renderCompraYCosto() {
            var compraTotal = toNumber(compraConIva);
            var ivaCompra = toNumber(ivaCompraPct);
            var divisorCompra = ivaCompra > 0 ? (1 + ivaCompra / 100) : 1;
            var compraSinIva = compraTotal / divisorCompra;

            setMoney(cfg.compraSinIvaOut, compraSinIva);
            setMoney(cfg.ivaCompraOut, compraTotal - compraSinIva);

            var costoReal = compraTotal + toNumber(envio) + toNumber(percepciones) + toNumber(otros);
            setMoney(cfg.costoRealOut, costoReal);
            setHidden(cfg.costoRealHidden, costoReal);
            return costoReal;
        }

        function renderDesgloseVenta() {
            var final_ = toNumber(precioFinal);
            var pct = ivaVentaPercent();
            var neto = pct > 0 ? final_ / (1 + pct / 100) : final_;
            setMoney(cfg.ventaSinIvaOut, neto);
            setMoney(cfg.ivaVentaOut, final_ - neto);
        }

        // Formulario único de producto: el aviso de precio bajo el costo queda a la vista mientras dure (S-07), y el
        // título de «Costos adicionales e IVA» dice el costo real sin abrir la sección. El servidor también avisa al guardar.
        var formulario = precioFinal && precioFinal.form;
        var avisoCosto = formulario && formulario.querySelector('[data-prod-aviso-costo]');
        var resumenCostos = formulario && formulario.querySelector('[data-prod-resumen-costos]');
        function renderAvisos(costoReal) {
            var final_ = toNumber(precioFinal);
            if (avisoCosto) avisoCosto.hidden = !(costoReal > 0 && final_ > 0 && final_ < costoReal);
            if (resumenCostos) {
                resumenCostos.textContent = costoReal > 0
                    ? 'Costo real $ ' + costoReal.toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })
                    : 'Sin costo';
            }
        }

        // Sin costo cargado (0 = «Sin costo», D-15 y DEC-02) la ganancia no se conoce: los campos quedan vacíos en vez de
        // mostrar el precio entero como ganancia y un 0 % que, al cargar el costo después, llevaría el precio al costo.
        // Desde ahí manda el precio: cargar o cambiar el costo deriva la ganancia en vez de mover el precio, tecla por
        // tecla y también al salir del campo. Deja de mandar cuando el usuario fija el margen o la ganancia, cuando no
        // hay precio o al abrir otro producto.
        var precioManda = false;

        function margenDesconocido() {
            precioManda = true;
            if (montoGanancia) { montoGanancia.value = ''; montoGanancia.placeholder = 'Sin costo'; }
            if (margenPct) { margenPct.value = ''; margenPct.placeholder = 'Sin costo'; }
        }

        function margenConocido() {
            if (montoGanancia) montoGanancia.placeholder = '';
            if (margenPct) margenPct.placeholder = '';
        }

        // origen: qué campo disparó el cambio, para evitar cálculos circulares.
        // 'costo'       → un componente del costo: manda el % (recalcula ganancia $ y precio final), salvo que mande el
        //                 precio (precioManda): entonces se calcula como 'precioFinal'.
        // 'margen'      → ganancia % manda: recalcula ganancia $ y precio final.
        // 'ganancia'    → ganancia $ manda: recalcula % y precio final.
        // 'precioFinal' → precio manual manda: recalcula ganancia real ($ y %).
        // 'alicuota'    → solo desglose: el precio final no cambia.
        function calcular(origen) {
            var costoReal = renderCompraYCosto();

            if (origen === 'margen' || origen === 'ganancia' || toNumber(precioFinal) <= 0) precioManda = false;
            if (origen === 'margen') origen = 'costo';
            else if (origen === 'costo' && precioManda) origen = 'precioFinal';

            if (origen === 'precioFinal') {
                if (costoReal > 0) {
                    var gananciaReal = toNumber(precioFinal) - costoReal;
                    margenConocido();
                    if (montoGanancia) montoGanancia.value = gananciaReal.toFixed(2);
                    if (margenPct) margenPct.value = ((gananciaReal / costoReal) * 100).toFixed(2);
                } else {
                    margenDesconocido();
                }
            } else if (origen === 'ganancia') {
                var gananciaPesos = toNumber(montoGanancia);
                precioFinal.value = (costoReal + gananciaPesos).toFixed(2);
                if (margenPct) margenPct.value = costoReal > 0 ? ((gananciaPesos / costoReal) * 100).toFixed(2) : '';
            } else if (origen !== 'alicuota') {
                margenConocido();
                var ganancia = costoReal * (toNumber(margenPct) / 100);
                if (montoGanancia) montoGanancia.value = ganancia.toFixed(2);
                precioFinal.value = (costoReal + ganancia).toFixed(2);
            }

            renderDesgloseVenta();
            renderAvisos(costoReal);
        }

        // Reintentos de recálculo al abrir la edición (abajo). Lo que escribe el usuario los corta: cada tecla ya
        // recalcula con todos los valores actuales, y un reintento posterior pisaría lo que está escribiendo.
        var reintentos = null;
        function cortarReintentos() {
            if (reintentos !== null) { window.clearInterval(reintentos); reintentos = null; }
        }
        function porUsuario(el, origen) {
            if (!el) return;
            ['input', 'change'].forEach(function (tipo) {
                el.addEventListener(tipo, function () { cortarReintentos(); calcular(origen); });
            });
        }

        [compraConIva, ivaCompraPct, envio, percepciones, otros].forEach(function (el) { porUsuario(el, 'costo'); });
        porUsuario(margenPct, 'margen');
        porUsuario(montoGanancia, 'ganancia');
        porUsuario(precioFinal, 'precioFinal');

        if (alicuotaVenta) {
            alicuotaVenta.addEventListener('change', function () {
                cortarReintentos();
                syncIvaHidden();
                calcular('alicuota');
            });
        }

        calcular(cfg.initOrigen || 'costo');

        // En edición, el JS externo carga los valores después de abrir el modal.
        // Recalcula varias veces sin bloquear la UI para tomar esos datos.
        // Usa initOrigen ('precioFinal') para derivar la ganancia real desde el
        // precio cargado sin pisarlo.
        if (cfg.modalId) {
            var modal = document.getElementById(cfg.modalId);
            if (modal) {
                // El modal es un <dialog> abierto con showModal(), que no toca la clase 'hidden':
                // está oculto si tiene esa clase o si es un <dialog> cerrado (atributo open).
                var estaOculto = function () {
                    return modal.classList.contains('hidden') || (modal.tagName === 'DIALOG' && !modal.open);
                };
                var recalcular = function () {
                    syncIvaHidden();
                    calcular(cfg.initOrigen || 'costo');
                };
                // Solo al pasar de oculto a visible: si se re-disparara con el modal ya
                // abierto, recalcular desde el margen redondeado pisaría un precio manual.
                var estabaOculto = estaOculto();
                new MutationObserver(function () {
                    var ocultoAhora = estaOculto();
                    if (estabaOculto && !ocultoAhora) {
                        // Otro producto: lo que mandaba en el anterior no sigue (los reintentos de abajo no lo tocan,
                        // para no perderlo si el usuario ya empezó a cargar el costo).
                        precioManda = false;
                        // populate() ya cargó los valores antes de abrir: se calcula enseguida
                        // (un guardado inmediato no debe enviar el costo sin calcular) y se
                        // repite para tomar lo que llegue después (alícuota, selects).
                        recalcular();
                        cortarReintentos();
                        var attempts = 0;
                        reintentos = window.setInterval(function () {
                            recalcular();
                            attempts += 1;
                            if (attempts >= 8) cortarReintentos();
                        }, 150);
                    }
                    estabaOculto = ocultoAhora;
                }).observe(modal, { attributes: true, attributeFilter: ['class', 'open'] });
            }
        }
    }

    // Sin modalId: el reintento de recálculo post-apertura solo aplica al modal de
    // edición (carga valores async). En el alta pisaría un precio final tipeado
    // rápido, porque el origen 'costo' re-deriva el precio desde el margen.
    bindPrecioProducto({
        initOrigen: 'costo',
        compraConIva: 'modal-precioCompra',
        ivaCompraPct: 'modal-porcentajeIVACompra',
        compraSinIvaOut: 'modal-precioCompraSinIva',
        ivaCompraOut: 'modal-ivaCompraImporte',
        envio: 'modal-costoEnvio',
        percepciones: 'modal-percepcionesCompra',
        otros: 'modal-otrosCostosCompra',
        costoRealOut: 'modal-costoRealFinal',
        costoRealHidden: 'modal-precioCompraRealFinal',
        margenPct: 'modal-margenPorcentaje',
        montoGanancia: 'modal-montoGanancia',
        precioFinal: 'modal-precioFinal',
        alicuotaVenta: 'modal-alicuotaIVAId',
        ivaVentaHidden: 'modal-porcentajeIVA',
        ventaSinIvaOut: 'modal-ventaSinIva',
        ivaVentaOut: 'modal-ivaVentaImporte'
    });

    bindPrecioProducto({
        modalId: 'modal-editar-producto',
        initOrigen: 'precioFinal',
        compraConIva: 'prod-edit-precioCompra',
        ivaCompraPct: 'prod-edit-porcentajeIVACompra',
        compraSinIvaOut: 'prod-edit-precioCompraSinIva',
        ivaCompraOut: 'prod-edit-ivaCompraImporte',
        envio: 'prod-edit-costoEnvio',
        percepciones: 'prod-edit-percepcionesCompra',
        otros: 'prod-edit-otrosCostosCompra',
        costoRealOut: 'prod-edit-costoRealFinal',
        costoRealHidden: 'prod-edit-precioCompraRealFinal',
        margenPct: 'prod-edit-margenPorcentaje',
        montoGanancia: 'prod-edit-montoGanancia',
        precioFinal: 'prod-edit-precioFinal',
        alicuotaVenta: 'prod-edit-alicuotaIVAId',
        ivaVentaHidden: 'prod-edit-porcentajeIVA',
        ventaSinIvaOut: 'prod-edit-ventaSinIva',
        ivaVentaOut: 'prod-edit-ivaVentaImporte'
    });
}());
