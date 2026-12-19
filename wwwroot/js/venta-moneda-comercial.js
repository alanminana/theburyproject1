// Fase 4.9: «Moneda de la venta» en el asistente (VP-02 a VP-05). Solo muestra lo que calculó el servidor (evento venta:totales de
// venta-create.js): total en la moneda de la venta y su equivalente en la otra, cotización con fuente y fecha. El servidor vuelve a
// exigir todo al guardar y al confirmar; este módulo no calcula importes.
(function () {
    'use strict';

    const ar = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const fecha = new Intl.DateTimeFormat('es-AR', { dateStyle: 'short', timeStyle: 'short' });
    const pesos = (v) => `$ ${ar.format(Number(v) || 0)}`;
    const dolares = (v) => `US$ ${ar.format(Number(v) || 0)}`;

    const root = document.querySelector('[data-moneda-comercial]');
    const hiddenCotizacion = document.querySelector('[data-moneda-comercial-cotizacion-id]');

    function monedaElegida() {
        const opcion = document.querySelector('[data-moneda-comercial-opcion]:checked')
            ?? document.querySelector('input[name="MonedaComercial"][type="hidden"]');
        return Number.parseInt(opcion?.value, 10) === 1 ? 'USD' : 'ARS';
    }

    function fila(etiqueta, valor, clase) {
        const div = document.createElement('div');
        div.className = 'flex justify-between gap-4';
        const a = document.createElement('span');
        a.className = 'text-slate-400';
        a.textContent = etiqueta;
        const b = document.createElement('span');
        b.className = clase || 'font-semibold text-slate-200';
        b.textContent = valor;
        div.append(a, b);
        return div;
    }

    // Una venta en USD se confirma y se factura en el mismo paso (VP-05): «Facturar al confirmar» queda tildado y fijo.
    function sincronizarFacturar(enUsd) {
        const check = document.getElementById('chk-facturar');
        if (!check) return;
        if (enUsd) {
            if (!check.dataset.monedaPrevio) check.dataset.monedaPrevio = check.checked ? '1' : '0';
            check.checked = true;
            check.disabled = true;
        } else if (check.dataset.monedaPrevio) {
            check.checked = check.dataset.monedaPrevio === '1';
            check.disabled = false;
            delete check.dataset.monedaPrevio;
        }
        let nota = document.getElementById('rev-facturar-usd');
        if (enUsd && !nota) {
            nota = document.createElement('p');
            nota.id = 'rev-facturar-usd';
            nota.className = 'mt-2 text-xs text-amber-200';
            nota.textContent = 'Venta en dólares: se confirma y se factura (en pesos) en el mismo paso.';
            check.closest('#rev-facturar-opcion')?.appendChild(nota);
        }
        if (nota) nota.hidden = !enUsd;
    }

    // Moneda de cobro (fase 4.8): en una venta en USD los billetes se comparan con el total pactado en US$.
    function sincronizarCobro(enUsd, totalUsd) {
        const cobro = document.querySelector('[data-moneda-cobro]');
        if (!cobro) return;
        if (enUsd && Number.isFinite(totalUsd)) cobro.dataset.totalUsd = String(totalUsd);
        else delete cobro.dataset.totalUsd;
        const condiciones = cobro.querySelector('[data-moneda-cobro-condiciones]');
        if (condiciones) condiciones.hidden = enUsd;
        cobro.dispatchEvent(new Event('input'));
    }

    function renderResumen(destino, moneda, enUsd) {
        destino.replaceChildren();
        if (!moneda) {
            destino.hidden = true;
            return;
        }
        if (!moneda.disponible) {
            destino.hidden = !enUsd || !moneda.motivo;
            if (moneda.motivo) destino.append(fila('Dólares', moneda.motivo, 'text-amber-200 text-right'));
            return;
        }
        destino.hidden = false;
        const cotizacion = `${pesos(moneda.cotizacion)} · ${moneda.cotizacionFuente || 'oficial comprador'}`
            + (moneda.cotizacionFechaUtc ? ` · ${fecha.format(new Date(moneda.cotizacionFechaUtc))}` : '');
        if (enUsd) {
            // En el asistente nada está pactado todavía: el total en US$ queda fijo al confirmar y facturar.
            destino.append(fila('Total en dólares (se fija al confirmar)', dolares(moneda.totalUsd), 'font-bold text-white'));
            if (moneda.descuentoUsd) destino.append(fila('Descuento', `-${dolares(moneda.descuentoUsd)}`));
            if (moneda.ajusteMedioPagoUsd) destino.append(fila(moneda.ajusteMedioPagoUsd < 0 ? 'Descuento por medio' : 'Recargo por medio', dolares(moneda.ajusteMedioPagoUsd)));
            if (moneda.armadosUsd) destino.append(fila('Armados', dolares(moneda.armadosUsd)));
            if (moneda.envioUsd) destino.append(fila('Envío', dolares(moneda.envioUsd)));
            destino.append(fila('Equivalente en pesos (se factura)', pesos(moneda.totalPesos)));
            destino.append(fila('Cotización vigente', cotizacion));
        } else {
            // Venta en pesos: equivalentes informativos («≈») del total y de lo que lo compone, a la misma cotización.
            const aprox = (v) => `≈ ${dolares(v)}`;
            destino.append(fila('Equivalente en dólares (informativo)', aprox(moneda.totalUsd), 'font-semibold text-white'));
            if (moneda.descuentoUsd) destino.append(fila('Descuento', `≈ -${dolares(moneda.descuentoUsd)}`));
            if (moneda.ajusteMedioPagoUsd) destino.append(fila(moneda.ajusteMedioPagoUsd < 0 ? 'Descuento por medio' : 'Recargo por medio', aprox(moneda.ajusteMedioPagoUsd)));
            if (moneda.armadosUsd) destino.append(fila('Armados', aprox(moneda.armadosUsd)));
            if (moneda.envioUsd) destino.append(fila('Envío', aprox(moneda.envioUsd)));
            destino.append(fila('Cotización', cotizacion));
        }
    }

    function actualizar(resultado) {
        const moneda = resultado?.moneda ?? null;
        const enUsd = monedaElegida() === 'USD';
        if (hiddenCotizacion && moneda?.disponible && moneda.cotizacionId) hiddenCotizacion.value = moneda.cotizacionId;
        document.querySelectorAll('[data-moneda-resumen]').forEach((destino) => renderResumen(destino, moneda, enUsd));
        sincronizarFacturar(enUsd);
        sincronizarCobro(enUsd && moneda?.disponible === true, Number(moneda?.totalUsd));
        // Total del asistente: en USD el importe que manda es el pactado.
        document.querySelectorAll('[data-moneda-total-usd]').forEach((el) => {
            el.hidden = !(enUsd && moneda?.disponible);
            el.textContent = enUsd && moneda?.disponible ? dolares(moneda.totalUsd) : '';
        });
    }

    if (!root && !document.querySelector('input[name="MonedaComercial"]')) return;
    document.addEventListener('venta:totales', (event) => actualizar(event.detail?.resultado));
    sincronizarFacturar(monedaElegida() === 'USD');
})();
