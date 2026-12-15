/*
 * Reglas globales para inputs de fecha, declaradas con data-fecha:
 *   hoy        -> min = hoy y, si está vacío, se completa con la fecha de hoy.
 *   hoy-libre  -> si está vacío se completa con hoy, SIN mínimo (campos que admiten fecha pasada con confirmación
 *                 explícita, p. ej. la vigencia retroactiva de punitorios: el servidor valida la regla).
 *   futura     -> min = hoy, sin completar (campos opcionales como "vence" o "hasta").
 *   nacimiento -> max = hoy, min = 01/01/1900 (el mismo piso que valida el servidor).
 * Si el input ya trae un valor pasado (edición de un registro histórico) no se impone
 * min, para no bloquear el submit de datos existentes.
 * Aplica a input[type=date] y [type=datetime-local], también a los insertados luego en el DOM.
 * «Hoy» y la hora son los comerciales de Argentina, los mismos que usa el servidor, y no los del reloj del navegador: con la PC en
 * otra zona (UTC, otro país) el día corría desde las 21:00. TheBury.ahoraComercial() los expone para otras validaciones de fecha.
 */
(function () {
    'use strict';

    var pad = function (n) { return String(n).padStart(2, '0'); };

    var formatoComercial = null;
    try {
        formatoComercial = new Intl.DateTimeFormat('en-CA', {
            timeZone: 'America/Argentina/Buenos_Aires', year: 'numeric', month: '2-digit', day: '2-digit',
            hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23'
        });
    } catch (e) { formatoComercial = null; }

    // { fecha: 'AAAA-MM-DD', hora: 'HH:mm', iso: 'AAAA-MM-DDTHH:mm:ss' } en hora comercial argentina.
    // Sin zonas horarias en Intl (navegador muy viejo) usa la hora del navegador, como antes.
    function ahoraComercial(d) {
        d = d || new Date();
        var p = { year: String(d.getFullYear()), month: pad(d.getMonth() + 1), day: pad(d.getDate()),
            hour: pad(d.getHours()), minute: pad(d.getMinutes()), second: pad(d.getSeconds()) };
        if (formatoComercial) formatoComercial.formatToParts(d).forEach(function (x) { p[x.type] = x.value; });
        var fecha = p.year + '-' + p.month + '-' + p.day, hora = p.hour + ':' + p.minute;
        return { fecha: fecha, hora: hora, iso: fecha + 'T' + hora + ':' + p.second };
    }

    window.TheBury = window.TheBury || {};
    window.TheBury.ahoraComercial = ahoraComercial;

    function aplicar(input) {
        var regla = input.getAttribute('data-fecha');
        if (!regla || input.dataset.fechaAplicada === '1') return;
        input.dataset.fechaAplicada = '1';

        var ahora = ahoraComercial();
        var esLocal = input.type === 'datetime-local';
        var hoy = ahora.fecha;
        var minimo = esLocal ? hoy + 'T00:00' : hoy;
        var valor = input.value || '';
        // DateTime sin inicializar llega como 0001-01-01.
        if (valor.indexOf('0001') === 0) { valor = ''; input.value = ''; }

        if (regla === 'nacimiento') {
            // Un piso de "hoy - 80 años" impedía cargar clientes mayores; coincide con ClienteViewModel (1900).
            input.max = hoy;
            input.min = '1900-01-01';
            return;
        }

        var esPasado = valor !== '' && valor.slice(0, 10) < hoy;
        if (!esPasado && regla !== 'hoy-libre') input.min = minimo;

        if ((regla === 'hoy' || regla === 'hoy-libre') && valor === '' && !input.readOnly && !input.disabled) {
            input.value = esLocal ? hoy + 'T' + ahora.hora : hoy;
        }
    }

    function barrer(raiz) {
        var lista = (raiz || document).querySelectorAll('input[data-fecha]');
        for (var i = 0; i < lista.length; i++) aplicar(lista[i]);
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', function () { barrer(); });
    else barrer();

    new MutationObserver(function (muts) {
        for (var i = 0; i < muts.length; i++) {
            var n = muts[i].addedNodes;
            for (var j = 0; j < n.length; j++) {
                if (n[j].nodeType !== 1) continue;
                if (n[j].matches && n[j].matches('input[data-fecha]')) aplicar(n[j]);
                else if (n[j].querySelectorAll) barrer(n[j]);
            }
        }
    }).observe(document.documentElement, { childList: true, subtree: true });
})();
