/* Configuración → Ventas y cobros (Medios de pago, Envíos y armados, Rentabilidad). Solo presentación: valida el servidor.
   Lo común (cambios sin guardar, mensajes junto al campo) está en configuracion-general.js. */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

    // ── Rentabilidad: escala de clasificación ──
    var escala = document.querySelector('[data-cfg-escala]');
    var formato = new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 });
    function dibujarEscala() {
        if (!escala) return;
        var bajo = document.querySelector('[data-cfg-bajo]').valueAsNumber;
        var alto = document.querySelector('[data-cfg-alto]').valueAsNumber;
        var aviso = document.querySelector('[data-cfg-escala-aviso]');
        var completo = !isNaN(bajo) && !isNaN(alto) && bajo >= 0 && bajo <= 100 && alto >= 0 && alto <= 100;
        var ordenado = completo && bajo < alto;
        aviso.hidden = !completo || ordenado;
        // Con un rango inválido la leyenda diría algo imposible: se oculta hasta corregirlo.
        document.querySelector('[data-cfg-leyenda]').hidden = completo && !ordenado;
        if (!ordenado) return;

        function tramo(nombre, x, ancho) {
            var rect = escala.querySelector('[data-cfg-tramo="' + nombre + '"]');
            rect.setAttribute('x', x);
            rect.setAttribute('width', ancho);
        }
        tramo('bajo', 0, bajo);
        tramo('medio', bajo, alto - bajo);
        tramo('alto', alto, 100 - alto);
        $$('[data-cfg-valor-bajo]').forEach(function (el) { el.textContent = formato.format(bajo) + ' %'; });
        $$('[data-cfg-valor-alto]').forEach(function (el) { el.textContent = formato.format(alto) + ' %'; });
    }

    ['input', 'change', 'cfg:restablecido'].forEach(function (evento) { document.addEventListener(evento, dibujarEscala); });
    dibujarEscala();
})();
