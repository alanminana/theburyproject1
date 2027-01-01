/* cuenta-por-pagar-listado.js — listado de Cuentas por pagar (CuentaPorPagar/Index_tw).
   La búsqueda en vivo (erp-listado.js) reemplaza solo la región de resultados (_CxpResultados), deja la dirección al día y avisa
   con «listado:resultados». Lo de arriba queda fuera de esa región:
   - «Comprobantes»: este script le copia la cantidad, ya calculada por el servidor (data-cxp-cantidad). «Le debés», «Vencido» y
     «Vence en 7 días» no dependen de la búsqueda (S-02): no se tocan;
   - «Registrar pago» y «Nuevo comprobante» ([data-cxp-vuelta]) llevan la vuelta a este lugar (returnUrl, S-11): se pone al día
     con la dirección nueva, así «Cancelar» vuelve con lo buscado. El servidor la valida igual (solo una dirección local).
   NO decide nada: solo copia texto y la dirección. */
(function () {
    'use strict';

    document.addEventListener('listado:resultados', function () {
        var region = document.getElementById('cxp-resultados');
        if (!region) return;

        var cantidad = document.querySelector('[data-cxp-resumen-cantidad]');
        if (cantidad && region.hasAttribute('data-cxp-cantidad')) cantidad.textContent = region.getAttribute('data-cxp-cantidad');

        var aca = location.pathname + location.search;
        document.querySelectorAll('a[data-cxp-vuelta]').forEach(function (enlace) {
            var destino = new URL(enlace.href, location.href);
            destino.searchParams.set('returnUrl', aca);
            enlace.href = destino.pathname + destino.search + destino.hash;
        });
    });
})();
