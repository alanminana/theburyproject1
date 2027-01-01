/* cuenta-por-pagar-imputacion.js — ayuda visual de los formularios de imputación (D-03).
   Pago ([data-cxp-monto-pago], campo oculto Monto): el importe del pago no se escribe; es la suma de lo que se le paga a cada
   factura (H-02). Este script la muestra y la copia al campo oculto, en centavos exactos. «Pagar el saldo»
   ([data-cxp-pagar-saldo]) pone el saldo de su fila, y se desmarca sola si el importe de la fila deja de ser ese saldo.
   «Marcar las vencidas» ([data-cxp-marcar-vencidas], solo en el pago) marca «Pagar el saldo» en cada fila vencida ([data-cxp-vencida]).
   Usar un saldo a favor, de una nota de crédito o un adelanto ([data-cxp-limite]): muestra lo que queda sin usar o lo que excede, y
   «Completar» ([data-cxp-saldo]) pone como máximo lo disponible menos lo usado en las otras filas.
   NO decide nada: las reglas (no sobreimputar, suma = monto, saldos) las valida y aplica el servidor.
   El anti doble envío lo pone el formulario con data-prevent-double-submit (shared-ui.js); el resumen de errores antes de
   enviar, erp-errores.js (evento erp:validar).
   También alterna el bloque del cheque emitido ([data-cxp-cheque], pago y anticipo): solo se ve con el medio que nombra.
   P-17: con un importe ambiguo («18.150») o mal escrito que todavía no se corrigió, el total muestra «—» y no un número falso
   (lo sabe input-rules.js: window.montoSinCorregir). Se recalcula al escribir, al cambiar y al salir de un campo.
   S-03: el botón dice el importe («Registrar pago de $ 81.000,00», «Usar $ 19.200,00») en [data-cxp-submit-importe], cuyo valor es
   lo que va antes del importe (« de », « »). Sin importe, o con uno que no se entiende, el botón queda con su texto solo. En el
   adelanto ([data-cxp-adelanto]) el importe es el que se escribe en el monto ([data-cxp-adelanto-monto]). */
(function () {
    'use strict';

    function numero(valor) {
        var n = parseFloat(valor);
        return isFinite(n) ? n : 0;
    }

    function centavos(valor) { return Math.round(valor * 100); }

    function filaDe(el) { return el.closest('[data-cxp-fila]') || el.parentElement; }

    // Sin input-rules.js (harness) ningún importe queda pendiente de corregir.
    function sinCorregir(campo) {
        return typeof window.montoSinCorregir === 'function' && !!window.montoSinCorregir(campo);
    }

    function iniciar(form) {
        var campos = Array.prototype.slice.call(form.querySelectorAll('[data-cxp-imputar]'));
        var montoPago = form.querySelector('[data-cxp-monto-pago]');
        var limite = form.querySelector('[data-cxp-limite]');
        var total = form.querySelector('[data-cxp-total]');
        var detalle = form.querySelector('[data-cxp-diferencia]');
        var enBoton = form.querySelector('[data-cxp-submit-importe]');
        var marcarVencidas = form.querySelector('[data-cxp-marcar-vencidas]');
        if (!total || !detalle || !campos.length) return;

        var anticipo = limite && limite.getAttribute('data-cxp-origen') === 'anticipo';
        var aviso = null; // explicación visible junto al botón cuando no queda disponible

        function casillaDe(campo) {
            var fila = filaDe(campo);
            return fila ? fila.querySelector('[data-cxp-pagar-saldo]') : null;
        }

        function campoDe(el) {
            var fila = filaDe(el);
            return fila ? fila.querySelector('[data-cxp-imputar]') : null;
        }

        function quitarAviso() {
            if (!aviso) return;
            aviso.campo.removeAttribute('aria-describedby');
            aviso.nota.remove();
            aviso = null;
        }

        // Centavos que «Completar» puede poner en la fila: su saldo, sin pasar lo que dejan libre las OTRAS filas.
        function importeSaldo(campo, saldo) {
            if (!limite) return centavos(saldo);
            var libre = campos.reduce(function (acc, c) {
                return c === campo ? acc : acc - Math.max(0, centavos(numero(c.value)));
            }, centavos(numero(limite.getAttribute('data-cxp-limite'))));
            return Math.max(0, Math.min(centavos(saldo), libre));
        }

        function avisarSinDisponible(campo) {
            var texto = 'No queda saldo disponible ' + (anticipo ? 'del anticipo' : 'de la nota de crédito') +
                '. Para usar «Completar» en esta fila, reducí el importe de otra.';
            var nota = document.createElement('p');
            nota.id = 'cxp-sin-disponible';
            nota.className = 'mt-1 font-semibold text-amber-300';
            nota.setAttribute('data-cxp-aviso', '');
            nota.textContent = texto;
            campo.parentElement.after(nota);
            campo.setAttribute('aria-describedby', nota.id);
            aviso = { campo: campo, nota: nota };
            detalle.textContent = texto; // el resumen es la región viva: así se anuncia
            marcar('exceso');
        }

        // El resumen es una región viva: solo se escribe si el texto cambia, así recalcular al salir de un campo no lo repite.
        function poner(el, texto) {
            if (el.textContent !== texto) el.textContent = texto;
        }

        // Refuerzo visual del texto (nunca lo reemplaza): ámbar si sobra.
        function marcar(tono) {
            detalle.classList.toggle('text-amber-300', tono === 'exceso');
        }

        function sumaImputada() {
            return campos.reduce(function (acc, c) { return acc + centavos(numero(c.value)); }, 0);
        }

        // «Pagar el saldo» marcada solo si la fila tiene exactamente su saldo.
        function sincronizarCasilla(campo) {
            var casilla = casillaDe(campo);
            if (!casilla) return;
            var saldo = centavos(numero(casilla.getAttribute('data-cxp-pagar-saldo')));
            casilla.checked = saldo > 0 && !sinCorregir(campo) && centavos(numero(campo.value)) === saldo;
        }

        function actualizar() {
            if (campos.some(sinCorregir)) {
                // El navegador lee «18.150» como 18,15: ese total sería falso. El envío lo frena input-rules.js.
                poner(total, '—');
                if (enBoton) poner(enBoton, '');
                if (montoPago) montoPago.value = '';
                marcar('');
                poner(detalle, 'Hay un importe que no se entiende: corregilo para ver el total.');
                return;
            }
            var suma = sumaImputada();
            poner(total, TheBury.formatCurrency(suma / 100));
            if (enBoton) poner(enBoton, suma > 0 ? enBoton.getAttribute('data-cxp-submit-importe') + TheBury.formatCurrency(suma / 100) : '');

            if (montoPago) {
                // El importe del pago es la suma: el servidor sigue exigiendo que coincidan.
                montoPago.value = suma > 0 ? (suma / 100).toFixed(2) : '';
                var pagadas = campos.filter(function (c) { return centavos(numero(c.value)) > 0; }).length;
                poner(detalle, suma <= 0
                    ? 'Marcá «Pagar el saldo» o escribí cuánto le pagás a cada factura.'
                    : 'Pagás ' + pagadas + (pagadas === 1 ? ' factura.' : ' facturas.'));
            } else if (limite) {
                var tope = centavos(numero(limite.getAttribute('data-cxp-limite')));
                marcar(suma > tope ? 'exceso' : '');
                poner(detalle, suma > tope
                    ? 'Supera en ' + TheBury.formatCurrency((suma - tope) / 100) + ' lo disponible.'
                    : 'Queda sin usar ' + TheBury.formatCurrency((tope - suma) / 100) + '.');
            }
        }

        form.addEventListener('input', function (e) {
            var el = e.target;
            if (el.matches && el.matches('[data-cxp-pagar-saldo]')) {
                var campo = campoDe(el);
                if (campo) campo.value = el.checked ? el.getAttribute('data-cxp-pagar-saldo') : '';
            } else if (el.matches && el.matches('[data-cxp-imputar]')) {
                sincronizarCasilla(el);
            }
            campos[0].setCustomValidity('');
            quitarAviso();
            actualizar();
        });
        // input-rules.js también decide al salir del campo y al cambiar el valor por programa si un importe quedó sin corregir.
        function alSalirOCambiar(e) {
            if (!e.target || !e.target.matches || !e.target.matches('[data-cxp-imputar]')) return;
            sincronizarCasilla(e.target);
            actualizar();
        }
        form.addEventListener('change', alSalirOCambiar);
        form.addEventListener('focusout', alSalirOCambiar);
        // «Marcar las vencidas»: cada fila vencida con su saldo completo, como si se marcara su «Pagar el saldo».
        if (marcarVencidas && montoPago) {
            marcarVencidas.hidden = false;
            marcarVencidas.addEventListener('click', function () {
                Array.prototype.forEach.call(form.querySelectorAll('[data-cxp-vencida]'), function (fila) {
                    var casilla = fila.querySelector('[data-cxp-pagar-saldo]');
                    var campo = fila.querySelector('[data-cxp-imputar]');
                    if (!casilla || !campo) return;
                    campo.value = casilla.getAttribute('data-cxp-pagar-saldo');
                    casilla.checked = true;
                });
                campos[0].setCustomValidity('');
                quitarAviso();
                actualizar();
            });
        }
        form.addEventListener('click', function (e) {
            var boton = e.target.closest('[data-cxp-saldo]');
            if (!boton || !form.contains(boton)) return;
            var campo = campoDe(boton);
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
        // Antes de enviar (erp-errores.js): sin ningún importe no hay nada que registrar. El servidor lo rechaza
        // igual; así el aviso sale junto con los demás datos que falten, en lugar de en otra vuelta.
        form.addEventListener('erp:validar', function () {
            campos[0].setCustomValidity(sumaImputada() > 0 ? ''
                : montoPago ? 'Elegí al menos una factura y cuánto le pagás.' : 'Escribí cuánto aplicás a al menos una factura.');
        });
        campos.forEach(sincronizarCasilla);
        actualizar();
    }

    // Adelanto: el botón repite el monto escrito («Registrar adelanto de $ 600,00»); sin monto, o con uno que no se entiende, no.
    function iniciarAdelanto(form) {
        var monto = form.querySelector('[data-cxp-adelanto-monto]');
        var enBoton = form.querySelector('[data-cxp-submit-importe]');
        if (!monto || !enBoton) return;

        function actualizar() {
            var cent = centavos(numero(monto.value));
            var texto = !sinCorregir(monto) && cent > 0
                ? enBoton.getAttribute('data-cxp-submit-importe') + TheBury.formatCurrency(cent / 100) : '';
            if (enBoton.textContent !== texto) enBoton.textContent = texto;
        }

        ['input', 'change', 'focusout'].forEach(function (evento) { monto.addEventListener(evento, actualizar); });
        actualizar();
    }

    // Medio del pago o del anticipo: botones de opción (o, en pantallas viejas, un select).
    function medioElegido(form) {
        var lista = form.querySelector('select[name="Medio"]');
        if (lista) return lista.value;
        var opcion = form.querySelector('input[name="Medio"]:checked');
        return opcion ? opcion.value : '';
    }

    // Cheque emitido (D1-A): el bloque [data-cxp-cheque="Cheque"] solo se ve con ese medio. Oculto, su selector queda
    // deshabilitado y no viaja: un cheque elegido antes de cambiar el medio no llega al servidor, que lo rechazaría. Sin
    // cheques para elegir, la línea [data-cxp-cheque-nota] (el número va en Referencia) también describe a Referencia.
    function iniciarCheque(bloque) {
        var form = bloque.closest('form');
        if (!form || !form.querySelector('[name="Medio"]')) return;
        var selector = bloque.querySelector('select[name="ChequeId"]');
        var nota = bloque.querySelector('[data-cxp-cheque-nota]');
        var referencia = form.querySelector('[name="Referencia"]');

        function describirReferencia(visible) {
            if (!nota || !nota.id || !referencia) return;
            var ids = (referencia.getAttribute('aria-describedby') || '').split(/\s+/)
                .filter(function (id) { return id && id !== nota.id; });
            if (visible) ids.push(nota.id);
            if (ids.length) referencia.setAttribute('aria-describedby', ids.join(' '));
            else referencia.removeAttribute('aria-describedby');
        }

        function aplicar() {
            var visible = medioElegido(form) === bloque.getAttribute('data-cxp-cheque');
            bloque.hidden = !visible;
            if (selector) selector.disabled = !visible;
            describirReferencia(visible);
        }

        form.addEventListener('change', function (e) {
            if (e.target && e.target.name === 'Medio') aplicar();
        });
        aplicar();
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('[data-cxp-imputacion]'), iniciar);
        Array.prototype.forEach.call(document.querySelectorAll('[data-cxp-adelanto]'), iniciarAdelanto);
        Array.prototype.forEach.call(document.querySelectorAll('[data-cxp-cheque]'), iniciarCheque);
    });
})();
