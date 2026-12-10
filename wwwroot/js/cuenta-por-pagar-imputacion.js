/* cuenta-por-pagar-imputacion.js — ayuda visual de los formularios de imputación (D-03).
   Solo muestra cuánto se imputó frente al monto del pago (o al saldo de la nota de crédito) y completa el saldo de una
   fila. NO decide nada: las reglas (no sobreimputar, suma = monto, saldos) las valida y aplica el servidor.
   El anti doble envío lo pone el formulario con data-prevent-double-submit (shared-ui.js). */
(function () {
    'use strict';

    function numero(valor) {
        var n = parseFloat(valor);
        return isFinite(n) ? n : 0;
    }

    function centavos(valor) { return Math.round(valor * 100); }

    function iniciar(form) {
        var campos = Array.prototype.slice.call(form.querySelectorAll('[data-cxp-imputar]'));
        var montoPago = form.querySelector('[data-cxp-monto-pago]');
        var limite = form.querySelector('[data-cxp-limite]');
        var total = form.querySelector('[data-cxp-total]');
        var detalle = form.querySelector('[data-cxp-diferencia]');
        if (!total || !detalle || !campos.length) return;

        // Refuerzo visual del texto (nunca lo reemplaza): verde si cierra, ámbar si sobra.
        function marcar(tono) {
            detalle.classList.toggle('text-emerald-300', tono === 'ok');
            detalle.classList.toggle('text-amber-300', tono === 'exceso');
        }

        function actualizar() {
            var suma = campos.reduce(function (acc, c) { return acc + centavos(numero(c.value)); }, 0);
            total.textContent = TheBury.formatCurrency(suma / 100);

            if (montoPago) {
                var objetivo = centavos(numero(montoPago.value));
                marcar(!objetivo || suma < objetivo ? '' : suma === objetivo ? 'ok' : 'exceso');
                if (!objetivo) {
                    detalle.textContent = 'Ingresá el monto del pago.';
                } else if (suma === objetivo) {
                    detalle.textContent = 'Coincide con el monto del pago.';
                } else if (suma < objetivo) {
                    detalle.textContent = 'Faltan ' + TheBury.formatCurrency((objetivo - suma) / 100) + ' por imputar.';
                } else {
                    detalle.textContent = 'Se imputó ' + TheBury.formatCurrency((suma - objetivo) / 100) + ' de más.';
                }
            } else if (limite) {
                var tope = centavos(numero(limite.getAttribute('data-cxp-limite')));
                var anticipo = limite.getAttribute('data-cxp-origen') === 'anticipo';
                marcar(suma > tope ? 'exceso' : '');
                detalle.textContent = suma > tope
                    ? 'Supera en ' + TheBury.formatCurrency((suma - tope) / 100) + (anticipo ? ' el saldo a favor del anticipo.' : ' el saldo de la nota de crédito.')
                    : 'Queda sin aplicar ' + TheBury.formatCurrency((tope - suma) / 100) + (anticipo ? ' del anticipo.' : ' de la nota de crédito.');
            }
        }

        form.addEventListener('input', actualizar);
        form.addEventListener('click', function (e) {
            var boton = e.target.closest('[data-cxp-saldo]');
            if (!boton || !form.contains(boton)) return;
            var campo = boton.parentElement.querySelector('[data-cxp-imputar]');
            if (campo) {
                campo.value = boton.getAttribute('data-cxp-saldo');
                actualizar();
                campo.focus();
            }
        });
        actualizar();
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('[data-cxp-imputacion]'), iniciar);
    });
})();
