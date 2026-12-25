/* cuenta-por-pagar-comprobante.js — «Nuevo comprobante» de Cuentas por pagar (D9 A): el total no se escribe; es el neto más el IVA,
   a la vista ([data-cxp-total-comprobante-texto]) y en el campo oculto ImporteTotal ([data-cxp-total-comprobante]), en centavos
   exactos. NO decide nada: el servidor vuelve a controlar que neto más IVA sea el total. */
(function () {
    'use strict';

    function centavos(valor) {
        var n = parseFloat(valor);
        return isFinite(n) ? Math.round(n * 100) : 0;
    }

    function iniciar(form) {
        var neto = form.querySelector('[data-cxp-neto]');
        var iva = form.querySelector('[data-cxp-iva]');
        var total = form.querySelector('[data-cxp-total-comprobante]');
        var texto = form.querySelector('[data-cxp-total-comprobante-texto]');
        if (!neto || !iva || !total || !texto) return;

        function actualizar() {
            var suma = centavos(neto.value) + centavos(iva.value);
            total.value = neto.value === '' && iva.value === '' ? '' : (suma / 100).toFixed(2);
            texto.textContent = TheBury.formatCurrency(suma / 100);
        }

        neto.addEventListener('input', actualizar);
        iva.addEventListener('input', actualizar);
        actualizar();
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('form[data-cxp-comprobante]'), iniciar);
    });
})();
