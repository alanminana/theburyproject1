/*
 * Calculadora de conteo de efectivo por denominación (Views/Caja/_ConteoDenominaciones.cshtml), compartida por el detalle de la caja
 * (pestaña Conciliación) y Cerrar caja. Es una ayuda del navegador: no se envía ni se guarda; el importe que vale es el que queda en
 * el campo del cierre. Suma en centavos (sin restos de coma flotante).
 *   - data-conteo-esperada: muestra la diferencia contra la caja física esperada.
 *   - data-conteo-destino: «Usar como efectivo contado» copia el total a ese campo y dispara input, para que caja-cerrar.js
 *     recalcule la diferencia (su región viva la anuncia); si la calculadora está en un <details>, se pliega y el foco pasa al
 *     campo, con la diferencia y la justificación al lado.
 *   - data-conteo-detalle: el mismo botón deja el desglose en ese texto libre, solo si está vacío o conserva el último desglose
 *     que escribió la calculadora (nunca pisa lo que escribió el cajero).
 * En Cerrar caja los campos están asociados (atributo form) a un formulario vacío propio, fuera del de cierre. Enter en una
 * cantidad pasa a la siguiente.
 */
(function () {
    'use strict';

    var money = new Intl.NumberFormat('es-AR', {
        style: 'currency',
        currency: 'ARS',
        minimumFractionDigits: 2
    });

    function parseNum(value) {
        var n = Number.parseFloat(String(value == null ? '' : value).replace(',', '.'));
        return Number.isFinite(n) ? n : 0;
    }

    function enPesos(centavos) {
        return money.format(centavos / 100);
    }

    function iniciar(box) {
        var esperadaAttr = box.getAttribute('data-conteo-esperada');
        var esperadaCentavos = esperadaAttr ? Math.round(parseNum(esperadaAttr) * 100) : null;
        var qtyInputs = Array.prototype.slice.call(box.querySelectorAll('[data-conteo-qty]'));
        var otrosInput = box.querySelector('[data-conteo-otros]');
        var otrosOut = box.querySelector('[data-conteo-otros-out]');
        var totalOut = box.querySelector('[data-conteo-total]');
        var difOut = box.querySelector('[data-conteo-diferencia]');
        var estadoOut = box.querySelector('[data-conteo-estado]');
        var usarBtn = box.querySelector('[data-conteo-usar]');
        var destinoId = box.getAttribute('data-conteo-destino');
        var destino = destinoId ? document.getElementById(destinoId) : null;
        var detalleId = box.getAttribute('data-conteo-detalle');
        var detalle = detalleId ? document.getElementById(detalleId) : null;
        var ultimoDesglose = null;
        var campos = qtyInputs.concat(otrosInput ? [otrosInput] : []);
        var touched = false;
        var totalCentavos = 0;

        function recalc() {
            var total = 0;
            qtyInputs.forEach(function (input) {
                var qty = Math.max(0, Math.floor(parseNum(input.value)));
                var subtotal = qty * Math.round(parseNum(input.getAttribute('data-conteo-valor')) * 100);
                total += subtotal;
                var cell = input.closest('tr') && input.closest('tr').querySelector('[data-conteo-subtotal]');
                if (cell) { cell.textContent = enPesos(subtotal); }
            });
            var otros = Math.max(0, Math.round(parseNum(otrosInput ? otrosInput.value : 0) * 100));
            total += otros;
            totalCentavos = total;
            if (otrosOut) { otrosOut.textContent = enPesos(otros); }
            if (totalOut) { totalOut.textContent = enPesos(total); }

            if (esperadaCentavos === null) { return; }
            var dif = total - esperadaCentavos;
            if (difOut) {
                var sign = dif > 0 ? '+ ' : (dif < 0 ? '− ' : '');
                difOut.textContent = sign + enPesos(Math.abs(dif));
                difOut.classList.toggle('text-emerald-400', touched && dif === 0);
                difOut.classList.toggle('text-amber-300', touched && dif > 0);
                difOut.classList.toggle('text-rose-400', touched && dif < 0);
            }
            if (estadoOut) {
                var chip, label;
                if (!touched) { chip = 'chip-neutral'; label = 'Cargá el conteo para ver la diferencia'; }
                else if (dif === 0) { chip = 'chip-ok'; label = 'Caja correcta'; }
                else if (dif < 0) { chip = 'chip-bad'; label = 'Falta efectivo'; }
                else { chip = 'chip-warn'; label = 'Sobra efectivo'; }
                var badge = document.createElement('span');
                badge.className = 'chip ' + chip;
                badge.textContent = label;
                estadoOut.replaceChildren(badge);
            }
        }

        // «4 × $ 1.000 · 3 × $ 500 · monedas/otros $ 35,50 · total $ 5.535,50»
        function desglose() {
            var partes = [];
            qtyInputs.forEach(function (input) {
                var qty = Math.max(0, Math.floor(parseNum(input.value)));
                if (qty > 0) {
                    partes.push(qty + ' × ' + enPesos(Math.round(parseNum(input.getAttribute('data-conteo-valor')) * 100)).replace(/,00$/, ''));
                }
            });
            var otros = Math.max(0, Math.round(parseNum(otrosInput ? otrosInput.value : 0) * 100));
            if (otros > 0) { partes.push('monedas/otros ' + enPesos(otros)); }
            partes.push('total ' + enPesos(totalCentavos));
            return 'Conteo por denominación: ' + partes.join(' · ');
        }

        function onInput() {
            touched = true;
            if (usarBtn) { usarBtn.disabled = false; }
            recalc();
        }

        campos.forEach(function (input, i) {
            input.addEventListener('input', onInput);
            input.addEventListener('keydown', function (event) {
                if (event.key !== 'Enter') { return; }
                event.preventDefault();
                var siguiente = campos[i + 1] || (usarBtn && !usarBtn.disabled ? usarBtn : null);
                if (siguiente) { siguiente.focus(); }
            });
        });

        if (usarBtn && destino) {
            usarBtn.addEventListener('click', function () {
                destino.value = (totalCentavos / 100).toFixed(2);
                destino.dispatchEvent(new Event('input', { bubbles: true }));
                destino.dispatchEvent(new Event('change', { bubbles: true }));
                if (detalle && (detalle.value.trim() === '' || detalle.value === ultimoDesglose)) {
                    ultimoDesglose = desglose();
                    detalle.value = ultimoDesglose;
                }
                var plegable = box.closest('details');
                if (plegable) { plegable.open = false; }
                destino.focus();
            });
        }

        recalc();
    }

    document.querySelectorAll('[data-conteo]').forEach(iniciar);

    // El formulario vacío al que se asocian los campos en Cerrar caja nunca se envía.
    document.querySelectorAll('form[data-conteo-formulario]').forEach(function (form) {
        form.addEventListener('submit', function (event) { event.preventDefault(); });
    });
})();
