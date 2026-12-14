/* cuenta-por-pagar-imputacion.js — ayuda visual de los formularios de imputación (D-03).
   Solo muestra cuánto se imputó frente al monto del pago (o al saldo de la nota de crédito) y completa el saldo de una
   fila. En nota de crédito y anticipo ([data-cxp-limite]) «Saldo» completa como máximo lo disponible menos lo imputado
   en las otras filas; el pago no tiene tope. [data-cxp-usar-total] copia el total imputado al monto del pago, solo al
   tocarlo. NO decide nada: las reglas (no sobreimputar, suma = monto, saldos) las valida y aplica el servidor.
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
        var usarTotal = montoPago && form.querySelector('[data-cxp-usar-total]');
        var limite = form.querySelector('[data-cxp-limite]');
        var total = form.querySelector('[data-cxp-total]');
        var detalle = form.querySelector('[data-cxp-diferencia]');
        if (!total || !detalle || !campos.length) return;

        var anticipo = limite && limite.getAttribute('data-cxp-origen') === 'anticipo';
        var aviso = null; // explicación visible junto al botón cuando no queda disponible

        function quitarAviso() {
            if (!aviso) return;
            aviso.campo.removeAttribute('aria-describedby');
            aviso.nota.remove();
            aviso = null;
        }

        // Centavos que «Saldo» puede poner en la fila: su saldo, sin pasar lo que dejan libre las OTRAS filas.
        function importeSaldo(campo, saldo) {
            if (!limite) return centavos(saldo);
            var libre = campos.reduce(function (acc, c) {
                return c === campo ? acc : acc - Math.max(0, centavos(numero(c.value)));
            }, centavos(numero(limite.getAttribute('data-cxp-limite'))));
            return Math.max(0, Math.min(centavos(saldo), libre));
        }

        function avisarSinDisponible(campo) {
            var texto = 'No queda saldo disponible ' + (anticipo ? 'del anticipo' : 'de la nota de crédito') +
                '. Para usar «Saldo» en esta fila, reducí el importe de otra.';
            var nota = document.createElement('p');
            nota.id = 'cxp-sin-disponible';
            nota.className = 'mt-1 text-xs text-amber-300';
            nota.setAttribute('data-cxp-aviso', '');
            nota.textContent = texto;
            campo.parentElement.after(nota);
            campo.setAttribute('aria-describedby', nota.id);
            aviso = { campo: campo, nota: nota };
            detalle.textContent = texto; // el resumen es la región viva: así se anuncia
            marcar('exceso');
        }

        // Refuerzo visual del texto (nunca lo reemplaza): verde si cierra, ámbar si sobra.
        function marcar(tono) {
            detalle.classList.toggle('text-emerald-300', tono === 'ok');
            detalle.classList.toggle('text-amber-300', tono === 'exceso');
        }

        function sumaImputada() {
            return campos.reduce(function (acc, c) { return acc + centavos(numero(c.value)); }, 0);
        }

        function actualizar() {
            var suma = sumaImputada();
            total.textContent = TheBury.formatCurrency(suma / 100);
            if (usarTotal) usarTotal.disabled = suma <= 0;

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
                marcar(suma > tope ? 'exceso' : '');
                detalle.textContent = suma > tope
                    ? 'Supera en ' + TheBury.formatCurrency((suma - tope) / 100) + (anticipo ? ' el saldo a favor del anticipo.' : ' el saldo de la nota de crédito.')
                    : 'Queda sin aplicar ' + TheBury.formatCurrency((tope - suma) / 100) + (anticipo ? ' del anticipo.' : ' de la nota de crédito.');
            }
        }

        form.addEventListener('input', function () {
            quitarAviso();
            actualizar();
        });
        form.addEventListener('click', function (e) {
            var boton = e.target.closest('[data-cxp-saldo]');
            if (!boton || !form.contains(boton)) return;
            var campo = boton.parentElement.querySelector('[data-cxp-imputar]');
            if (!campo) return;
            var saldo = boton.getAttribute('data-cxp-saldo');
            var importe = importeSaldo(campo, numero(saldo));
            quitarAviso();
            if (limite && importe <= 0) {
                actualizar();
                campo.focus();
                avisarSinDisponible(campo);
                return;
            }
            // Si entra el saldo completo se conserva el texto del servidor; si no, punto decimal y dos cifras.
            campo.value = importe === centavos(numero(saldo)) ? saldo : (importe / 100).toFixed(2);
            actualizar();
            campo.focus();
        });
        // El foco queda en el botón: el resultado lo anuncia el resumen, que ya es la región viva.
        if (usarTotal) usarTotal.addEventListener('click', function () {
            var suma = sumaImputada();
            if (suma <= 0) return;
            montoPago.value = (suma / 100).toFixed(2);
            actualizar();
        });
        actualizar();
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('[data-cxp-imputacion]'), iniciar);
    });
})();
