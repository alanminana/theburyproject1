/* Interacciones de Reportes: atajos de período, orden de fechas, detalle de comisiones y rankings.
   Solo presentación: el servidor sigue validando el rango y calculando todas las cifras. */
(function () {
    'use strict';

    var MENSAJE_RANGO = 'La fecha desde no puede ser posterior a la fecha hasta.';

    // Fecha de hoy en Argentina (la misma referencia comercial que usa el servidor), como AAAA-MM-DD.
    function hoyArgentina() {
        var partes = {};
        new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Argentina/Buenos_Aires', year: 'numeric', month: '2-digit', day: '2-digit' })
            .formatToParts(new Date()).forEach(function (p) { partes[p.type] = p.value; });
        return partes.year + '-' + partes.month + '-' + partes.day;
    }

    function rango(periodo, hoy) {
        var anio = Number(hoy.slice(0, 4)), mes = Number(hoy.slice(5, 7));
        var dos = function (n) { return (n < 10 ? '0' : '') + n; };
        switch (periodo) {
            case 'hoy': return [hoy, hoy];
            case 'mes': return [anio + '-' + dos(mes) + '-01', hoy];
            case 'mes-anterior': {
                var a = mes === 1 ? anio - 1 : anio, m = mes === 1 ? 12 : mes - 1;
                return [a + '-' + dos(m) + '-01', a + '-' + dos(m) + '-' + dos(new Date(Date.UTC(a, m, 0)).getUTCDate())];
            }
            case 'anio': return [anio + '-01-01', hoy];
            default: return null;
        }
    }

    function campos(form) {
        return [form.querySelector('input[name="FechaDesde"]'), form.querySelector('input[name="FechaHasta"]')];
    }

    // Marca el par de fechas cuando el rango está invertido y devuelve si el envío puede seguir.
    function validar(form) {
        var par = campos(form), desde = par[0], hasta = par[1];
        var error = form.querySelector('[data-rep-error-rango]');
        if (!desde || !hasta || !error) return true;
        var invertido = !!desde.value && !!hasta.value && desde.value > hasta.value;
        [desde, hasta].forEach(function (c) {
            if (invertido) { c.setAttribute('aria-invalid', 'true'); c.setAttribute('aria-describedby', error.id); }
            else { c.removeAttribute('aria-invalid'); c.removeAttribute('aria-describedby'); }
        });
        error.textContent = invertido ? MENSAJE_RANGO : '';
        error.hidden = !invertido;
        return !invertido;
    }

    function sincronizarAtajos(form) {
        var par = campos(form), hoy = hoyArgentina();
        if (!par[0] || !par[1]) return;
        form.querySelectorAll('[data-rep-periodo]').forEach(function (boton) {
            var r = rango(boton.dataset.repPeriodo, hoy);
            boton.setAttribute('aria-pressed', String(!!r && r[0] === par[0].value && r[1] === par[1].value));
        });
    }

    document.querySelectorAll('form[data-rep-filtros]').forEach(function (form) {
        sincronizarAtajos(form);
        form.addEventListener('input', function (e) {
            if (e.target.type !== 'date') return;
            sincronizarAtajos(form);
            if (form.querySelector('[aria-invalid="true"]')) validar(form);
        });
    });

    // Captura: corre antes que el bloqueo de doble envío (shared-ui.js), que respeta defaultPrevented.
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!form.matches || !form.matches('form[data-rep-filtros]') || validar(form)) return;
        e.preventDefault();
        campos(form)[0].focus();
    }, true);

    document.addEventListener('click', function (e) {
        var atajo = e.target.closest('[data-rep-periodo]');
        if (atajo) {
            var form = atajo.closest('form'), par = campos(form), r = rango(atajo.dataset.repPeriodo, hoyArgentina());
            if (r && par[0] && par[1]) {
                par[0].value = r[0];
                par[1].value = r[1];
                sincronizarAtajos(form);
                validar(form);
            }
            return;
        }
        var boton = e.target.closest('[data-rank-toggle]');
        if (!boton) return;
        var grupo = boton.dataset.rankToggle;
        document.querySelectorAll('[data-rank-toggle="' + grupo + '"]').forEach(function (b) {
            b.setAttribute('aria-pressed', b === boton ? 'true' : 'false');
        });
        document.querySelectorAll('[data-rank-list="' + grupo + '"]').forEach(function (l) {
            l.hidden = l.dataset.rankKey !== boton.dataset.rankTarget;
        });
    });

    // Fila de vendedor (csp-actions: data-action="call"). El botón interior da acceso por teclado: su click sube a la fila.
    window.toggleVendorDetail = function (detailId, fila) {
        var detalle = document.getElementById(detailId);
        if (!detalle) return;
        var abrir = detalle.hidden;
        detalle.hidden = !abrir;
        var boton = fila.querySelector('[aria-controls="' + detailId + '"]');
        if (boton) boton.setAttribute('aria-expanded', String(abrir));
        var icono = fila.querySelector('[data-toggle-icon="' + detailId + '"]');
        if (icono) icono.textContent = abrir ? 'expand_less' : 'expand_more';
        fila.classList.toggle('rep-abierta', abrir);
    };

    // Regiones con aviso de desplazamiento horizontal (componente compartido).
    if (window.TheBury && window.TheBury.initHorizontalScrollAffordance) {
        document.querySelectorAll('.rep-page [data-oc-scroll]').forEach(window.TheBury.initHorizontalScrollAffordance);
    }
})();
