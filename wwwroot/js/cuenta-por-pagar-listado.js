/* cuenta-por-pagar-listado.js — listado de Cuentas por pagar (CuentaPorPagar/Index_tw).
   La búsqueda en vivo (erp-listado.js) reemplaza solo la región de resultados (_CxpResultados) y avisa con «listado:resultados».
   El resumen de arriba («Saldo pendiente» y «Comprobantes») queda fuera de esa región: este script le copia el saldo, la cantidad
   y si hay filtros, ya calculados y con formato por el servidor (data-cxp-saldo, data-cxp-cantidad, data-cxp-filtrado).
   NO decide nada: solo copia texto; el saldo lo calcula CuentaPorPagarService. */
(function () {
    'use strict';

    document.addEventListener('listado:resultados', function () {
        var region = document.getElementById('cxp-resultados');
        if (!region) return;

        var saldo = document.querySelector('[data-cxp-resumen-saldo]');
        var cantidad = document.querySelector('[data-cxp-resumen-cantidad]');
        var nota = document.querySelector('[data-cxp-resumen-nota]');

        if (saldo && region.hasAttribute('data-cxp-saldo')) saldo.textContent = region.getAttribute('data-cxp-saldo');
        if (cantidad && region.hasAttribute('data-cxp-cantidad')) cantidad.textContent = region.getAttribute('data-cxp-cantidad');
        if (nota) {
            var filtrado = region.getAttribute('data-cxp-filtrado') === 'true';
            nota.textContent = nota.getAttribute(filtrado ? 'data-texto-filtrado' : 'data-texto') || nota.textContent;
        }
    });
})();
