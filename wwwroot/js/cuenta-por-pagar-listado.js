/* cuenta-por-pagar-listado.js — las vistas con búsqueda en vivo de «Facturas y pagos»: Facturas (CuentaPorPagar/Index_tw) y Pagos
   hechos (Tesoreria/Index_tw).
   La búsqueda en vivo (erp-listado.js) reemplaza solo la región de resultados, deja la dirección al día y avisa con
   «listado:resultados». Lo de arriba queda fuera de esa región.
   Facturas (#cxp-resultados):
   - «Comprobantes»: este script le copia la cantidad, ya calculada por el servidor (data-cxp-cantidad). «Le debés», «Vencido» y
     «Vence en 7 días» no dependen de la búsqueda (S-02): no se tocan;
   - «Registrar pago» y «Nuevo comprobante» ([data-cxp-vuelta]) llevan la vuelta a este lugar (returnUrl, S-11): se pone al día
     con la dirección nueva, así «Cancelar» vuelve con lo buscado. El servidor la valida igual (solo una dirección local).
   Pagos hechos (#tes-resultados, tanda 7 de Proveedores): el período, cada cuenta y la vuelta de la ventana «Cuentas de pago»
   ([data-tes-busqueda]) conservan la búsqueda. Un enlace y una vuelta (returnUrl) cambian su «busqueda»; el campo oculto
   «busqueda» del período toma el valor y, sin búsqueda, no se envía.
   NO decide nada: solo copia texto y la dirección. */
(function () {
    'use strict';

    function conBusqueda(direccion, busqueda) {
        var destino = new URL(direccion, location.href);
        if (busqueda) destino.searchParams.set('busqueda', busqueda);
        else destino.searchParams.delete('busqueda');
        return destino.pathname + destino.search + destino.hash;
    }

    document.addEventListener('listado:resultados', function () {
        var region = document.getElementById('cxp-resultados');
        if (region) {
            var cantidad = document.querySelector('[data-cxp-resumen-cantidad]');
            if (cantidad && region.hasAttribute('data-cxp-cantidad')) cantidad.textContent = region.getAttribute('data-cxp-cantidad');

            var aca = location.pathname + location.search;
            document.querySelectorAll('a[data-cxp-vuelta]').forEach(function (enlace) {
                var destino = new URL(enlace.href, location.href);
                destino.searchParams.set('returnUrl', aca);
                enlace.href = destino.pathname + destino.search + destino.hash;
            });
        }

        if (document.getElementById('tes-resultados')) {
            var busqueda = new URLSearchParams(location.search).get('busqueda') || '';
            document.querySelectorAll('[data-tes-busqueda]').forEach(function (el) {
                if (el instanceof HTMLAnchorElement) {
                    el.href = conBusqueda(el.href, busqueda);
                } else if (el instanceof HTMLInputElement && el.name === 'busqueda') {
                    el.value = busqueda;
                    el.disabled = !busqueda;
                } else if (el instanceof HTMLInputElement) {
                    el.value = conBusqueda(el.value, busqueda);
                }
            });
        }
    });
})();
