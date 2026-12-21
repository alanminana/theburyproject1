// Fase 4.9: «Moneda de la venta» en el asistente (VP-02 a VP-05). Solo muestra lo que calculó el servidor (evento venta:totales de
// venta-create.js): total en la moneda de la venta y su equivalente en la otra, cotización con fuente y fecha. El servidor vuelve a
// exigir todo al guardar y al confirmar; este módulo no calcula importes.
(function () {
    'use strict';

    const { formatCurrency, formatUsd, cuentaEnRenglones, mostrarTotalUsd } = window.TheBury;
    const fecha = new Intl.DateTimeFormat('es-AR', { dateStyle: 'short', timeStyle: 'short', hourCycle: 'h23' });

    const root = document.querySelector('[data-moneda-comercial]');
    const hiddenCotizacion = document.querySelector('[data-moneda-comercial-cotizacion-id]');

    function monedaElegida() {
        const opcion = document.querySelector('[data-moneda-comercial-opcion]:checked')
            ?? document.querySelector('input[name="MonedaComercial"][type="hidden"]');
        return Number.parseInt(opcion?.value, 10) === 1 ? 'USD' : 'ARS';
    }

    // Una venta en USD se confirma y se factura en el mismo paso (VP-05): «Facturar ahora» queda tildado y fijo.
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
            nota.className = 'erp-campo__ayuda';
            nota.textContent = 'Una venta en dólares se factura al cobrarla. La factura sale en pesos.';
            check.closest('#rev-facturar-opcion')?.appendChild(nota);
        }
        if (nota) nota.hidden = !enUsd;
        window.VentaWizard?.refreshStepGating?.();
    }

    // Moneda de cobro (fase 4.8): en una venta en USD los billetes se comparan con el total pactado en US$.
    function sincronizarCobro(enUsd, totalUsd) {
        const cobro = document.querySelector('[data-moneda-cobro]');
        if (!cobro) return;
        if (enUsd && Number.isFinite(totalUsd)) cobro.dataset.totalUsd = String(totalUsd);
        else delete cobro.dataset.totalUsd;
        cobro.dispatchEvent(new Event('input'));
    }

    // Lo que compone el total. El signo va antes de la moneda: «-US$ 0,45».
    function componentes(moneda, aprox) {
        const importe = (v) => `${aprox}${v < 0 ? '-' : ''}${formatUsd(Math.abs(v))}`;
        const ajuste = moneda.ajusteMedioPagoUsd;
        return [
            moneda.armadosUsd && { concepto: 'Armado', importe: importe(moneda.armadosUsd) },
            moneda.envioUsd && { concepto: 'Envío', importe: importe(moneda.envioUsd) },
            ajuste && { concepto: `${ajuste < 0 ? 'Descuento' : 'Recargo'} por forma de pago`, importe: importe(ajuste) },
            moneda.descuentoUsd && { concepto: 'Descuento incluido', importe: importe(-moneda.descuentoUsd) }
        ].filter(Boolean);
    }

    // En «Forma de pago», solo el total en la otra moneda y el dólar aplicado; en «Revisar», la cuenta completa.
    function renderResumen(destino, moneda, enUsd) {
        destino.replaceChildren();
        const motivo = enUsd && moneda && !moneda.disponible ? moneda.motivo : null;
        destino.hidden = !moneda?.disponible && !motivo;
        if (motivo) {
            const aviso = document.createElement('p');
            aviso.className = 'erp-campo__error';
            aviso.dataset.monedaMotivo = '';
            aviso.textContent = motivo;
            destino.append(aviso);
        }
        if (!moneda?.disponible) return;

        const dolar = {
            concepto: 'Dólar a',
            importe: formatCurrency(moneda.cotizacion),
            nota: [moneda.cotizacionFuente || 'Oficial comprador', moneda.cotizacionFechaUtc && fecha.format(new Date(moneda.cotizacionFechaUtc))]
                .filter(Boolean).join(' · ')
        };
        const completa = 'monedaCompleta' in destino.dataset;
        if (completa) {
            const titulo = document.createElement('h4');
            titulo.className = 'erp-cuenta__titulo';
            titulo.textContent = enUsd ? 'En dólares' : 'En dólares sería, a modo informativo';
            destino.append(titulo);
        }
        destino.append(cuentaEnRenglones(enUsd
            ? [
                ...(completa ? componentes(moneda, '') : []),
                // En el asistente nada está pactado todavía: el total en US$ queda fijo al confirmar y facturar.
                { concepto: 'Total de la venta', importe: formatUsd(moneda.totalUsd), resultado: true },
                ...(completa ? [] : [{ concepto: 'Se factura en pesos', importe: formatCurrency(moneda.totalPesos) }]),
                dolar
            ]
            : [
                ...(completa ? componentes(moneda, '≈ ') : []),
                { concepto: completa ? 'Total' : 'En dólares sería', importe: `≈ ${formatUsd(moneda.totalUsd)}` },
                dolar
            ]));
    }

    function actualizar(resultado) {
        const moneda = resultado?.moneda ?? null;
        const enUsd = monedaElegida() === 'USD';
        const pactable = enUsd && moneda?.disponible === true;
        if (hiddenCotizacion && moneda?.disponible && moneda.cotizacionId) hiddenCotizacion.value = moneda.cotizacionId;
        document.querySelectorAll('[data-moneda-resumen]').forEach((destino) => renderResumen(destino, moneda, enUsd));
        document.querySelectorAll('[data-moneda-factura-titulo]').forEach((titulo) => { titulo.hidden = !pactable; });
        sincronizarFacturar(enUsd);
        sincronizarCobro(pactable, Number(moneda?.totalUsd));
        mostrarTotalUsd(document.querySelector('.venta-resumen__total'), pactable ? moneda.totalUsd : null);
    }

    if (!root && !document.querySelector('input[name="MonedaComercial"]')) return;
    document.addEventListener('venta:totales', (event) => actualizar(event.detail?.resultado));
    sincronizarFacturar(monedaElegida() === 'USD');
})();
