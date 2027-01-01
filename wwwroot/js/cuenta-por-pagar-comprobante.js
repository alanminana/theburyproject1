/* cuenta-por-pagar-comprobante.js — «Nuevo comprobante» de Cuentas por pagar (D9 A): el total no se escribe; es el neto más el IVA,
   a la vista ([data-cxp-total-comprobante-texto]) y en el campo oculto ImporteTotal ([data-cxp-total-comprobante]), en centavos
   exactos. NO decide nada: el servidor vuelve a controlar que neto más IVA sea el total.
   P-17: si el neto o el IVA tienen un importe ambiguo («121.000») o mal escrito que todavía no se corrigió, el total muestra «—»
   y no un número falso (lo sabe input-rules.js: window.montoSinCorregir). Se recalcula al escribir, al cambiar y al salir. */
(function () {
    'use strict';

    function centavos(valor) {
        var n = parseFloat(valor);
        return isFinite(n) ? Math.round(n * 100) : 0;
    }

    // Sin input-rules.js (harness) ningún importe queda pendiente de corregir.
    function sinCorregir(campo) {
        return typeof window.montoSinCorregir === 'function' && !!window.montoSinCorregir(campo);
    }

    function iniciar(form) {
        var neto = form.querySelector('[data-cxp-neto]');
        var iva = form.querySelector('[data-cxp-iva]');
        var total = form.querySelector('[data-cxp-total-comprobante]');
        var texto = form.querySelector('[data-cxp-total-comprobante-texto]');
        if (!neto || !iva || !total || !texto) return;

        // El total es una región viva: solo se escribe si cambia.
        function mostrar(valor) {
            if (texto.textContent !== valor) texto.textContent = valor;
        }

        function actualizar() {
            if (sinCorregir(neto) || sinCorregir(iva)) {
                // El navegador lee «121.000» como 121: ese total sería falso. El envío lo frena input-rules.js.
                total.value = '';
                mostrar('—');
                return;
            }
            var suma = centavos(neto.value) + centavos(iva.value);
            total.value = neto.value === '' && iva.value === '' ? '' : (suma / 100).toFixed(2);
            mostrar(TheBury.formatCurrency(suma / 100));
        }

        ['input', 'change', 'blur'].forEach(function (evento) {
            neto.addEventListener(evento, actualizar);
            iva.addEventListener(evento, actualizar);
        });
        actualizar();
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('form[data-cxp-comprobante]'), iniciar);
    });
})();
