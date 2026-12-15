// Botón flotante de reporte (_Layout, .floating-ticket-action): se aparta mientras tapa una acción del contenido o el foco.
// El <main> deja 6rem libres al pie, pero al desplazarse una barra de acciones cruza la franja del flotante y quedaba
// cubierta (B3: «Guardar borrador» de Mercado Libre). Mientras haya un botón o enlace debajo, o el elemento con foco cruce
// su franja, el flotante se oculta y vuelve apenas la franja queda libre. Solo actúa cuando se ve (más de 1400 px,
// layout.css). Al enfocar con teclado, scroll-padding-bottom en el <main> (layout.css) además deja el foco fuera de la franja.
(function () {
    'use strict';

    var boton = document.querySelector('.floating-ticket-action');
    var main = document.getElementById('main-content');
    if (!boton || !main || typeof document.elementsFromPoint !== 'function') { return; }

    // Lo que el flotante no puede tapar al desplazarse: las acciones (botones y enlaces) de las que cubriría al menos un cuarto
    // del ancho. Quedan fuera a propósito los campos y las acciones de ancho completo (encabezados plegables): el flotante solo
    // tapa su extremo y, en un formulario largo, desaparecería casi todo el tiempo. Lo mismo las acciones de fila de las tablas
    // en un listado. Un campo o una fila con el foco sí lo apartan (ver focoTapado).
    var ACCION = 'a[href], button, summary, [role="button"], input[type="submit"], input[type="button"], input[type="reset"]';
    var MARGEN = 8;   // aire alrededor del flotante, en px
    var PASOS = 4;    // muestras por lado (5 x 5 puntos): una cada ~15 px
    var CUARTO = 0.25; // parte del ancho de la acción que tiene que quedar bajo el flotante

    function accionEn(x, y, r) {
        var pila = document.elementsFromPoint(x, y);
        for (var i = 0; i < pila.length; i++) {
            var el = pila[i];
            if (el === boton || boton.contains(el)) { continue; }
            // Lo que está más arriba en ese punto decide: si no es del contenido (otro panel encima), no hay nada que tapar.
            if (!main.contains(el) || el === main) { return false; }
            var accion = el.closest(ACCION);
            if (!accion || !main.contains(accion) || accion.closest('table')) { return false; }
            var a = accion.getBoundingClientRect();
            var cruce = Math.min(a.right, r.right + MARGEN) - Math.max(a.left, r.left - MARGEN);
            return cruce >= a.width * CUARTO;
        }
        return false;
    }

    function tapaUnaAccion(r) {
        var ancho = r.width + 2 * MARGEN, alto = r.height + 2 * MARGEN;
        for (var i = 0; i <= PASOS; i++) {
            for (var j = 0; j <= PASOS; j++) {
                if (accionEn(r.left - MARGEN + ancho * i / PASOS, r.top - MARGEN + alto * j / PASOS, r)) { return true; }
            }
        }
        return false;
    }

    // WCAG 2.4.11: el elemento con foco del contenido nunca queda debajo del flotante.
    function focoTapado(r) {
        var foco = document.activeElement;
        if (!foco || foco === main || !main.contains(foco)) { return false; }
        var f = foco.getBoundingClientRect();
        return f.right > r.left - MARGEN && f.left < r.right + MARGEN && f.bottom > r.top - MARGEN && f.top < r.bottom + MARGEN;
    }

    var pendiente = false;
    function revisar() {
        pendiente = false;
        // Oculto por ancho (display: none): no hay nada que decidir.
        if (boton.getClientRects().length === 0) { boton.classList.remove('is-apartado'); return; }
        // Con el foco en el propio botón no se esconde: el foco quedaría en un elemento invisible.
        var r = boton.getBoundingClientRect();
        var apartar = document.activeElement !== boton && (focoTapado(r) || tapaUnaAccion(r));
        boton.classList.toggle('is-apartado', apartar);
    }

    function programar() {
        if (pendiente) { return; }
        pendiente = true;
        requestAnimationFrame(revisar);
    }

    main.addEventListener('scroll', programar, { passive: true });
    document.addEventListener('focusin', programar);
    document.addEventListener('focusout', programar);
    main.addEventListener('click', programar, { passive: true });
    window.addEventListener('resize', programar, { passive: true });
    window.addEventListener('load', programar);
    programar();
})();
