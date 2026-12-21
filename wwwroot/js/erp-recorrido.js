/* Recorridos guiados de una pantalla (CatalogoAyuda → <script type="application/json" id="erp-recorridos"> en _Layout) sobre Driver.js
   (wwwroot/lib/driver.js). Un recorrido solo resalta y explica: no completa campos, no permite accionar lo resaltado y bloquea el envío de
   formularios mientras dura. Se inicia desde la ayuda («Recorrer esta pantalla») o con ?recorrido=<clave> desde el centro de ayuda. */
(function () {
    'use strict';

    var datos = document.getElementById('erp-recorridos');
    var libreria = window.driver && window.driver.js && window.driver.js.driver;
    if (!datos || typeof libreria !== 'function') return;

    var recorridos;
    try {
        recorridos = JSON.parse(datos.textContent);
    } catch (e) {
        return;
    }
    if (!Array.isArray(recorridos) || recorridos.length === 0) return;

    var reducido = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var activo = null;

    function escapar(texto) {
        return window.TheBury && typeof window.TheBury.escapeHtml === 'function'
            ? window.TheBury.escapeHtml(texto)
            : String(texto).replace(/[&<>"']/g, function (c) {
                return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
            });
    }

    function visible(el) {
        if (!el || el.closest('[hidden], [inert]')) return false;
        var estilo = getComputedStyle(el);
        return el.getClientRects().length > 0 && estilo.visibility !== 'hidden';
    }

    function buscar(ancla) {
        try {
            return document.querySelector(ancla);
        } catch (e) {
            return null;
        }
    }

    function bloquearEnvio(e) {
        e.preventDefault();
        e.stopImmediatePropagation();
    }

    function iniciar(clave) {
        if (activo && activo.isActive()) return;
        var recorrido = recorridos.filter(function (r) { return r.clave === clave; })[0] || recorridos[0];
        var origen = document.activeElement;

        var pasos = [{
            popover: { title: escapar(recorrido.titulo), description: escapar(recorrido.introduccion) }
        }];
        recorrido.pasos.forEach(function (paso) {
            var elemento = buscar(paso.ancla);
            if (!visible(elemento)) return;
            pasos.push({
                element: elemento,
                popover: { title: escapar(paso.titulo), description: escapar(paso.texto) }
            });
        });

        document.addEventListener('submit', bloquearEnvio, true);

        activo = libreria({
            steps: pasos,
            popoverClass: 'erp-recorrido',
            showProgress: true,
            progressText: '{{current}} de {{total}}',
            nextBtnText: 'Siguiente',
            prevBtnText: 'Anterior',
            doneBtnText: 'Terminar',
            closeBtnLabel: 'Cerrar el recorrido',
            disableActiveInteraction: true,
            allowKeyboardControl: true,
            overlayClickBehavior: 'none',
            focus: 'popover',
            animate: !reducido,
            // Desplazamiento inmediato: con el suave, una flecha pulsada mientras la pantalla se mueve se perdía (Driver.js la descarta).
            smoothScroll: false,
            stagePadding: 6,
            stageRadius: 10,
            onPopoverRender: function (popover) {
                // El globo ya es role=dialog con el título como nombre; se suma el texto como descripción y el ícono de cerrar del ERP.
                popover.description.id = 'driver-popover-description';
                popover.wrapper.setAttribute('aria-describedby', 'driver-popover-description');
                popover.closeButton.innerHTML = '<span class="material-symbols-outlined" aria-hidden="true">close</span>';
                popover.closeButton.setAttribute('aria-label', 'Cerrar el recorrido');
            },
            onDestroyed: function () {
                document.removeEventListener('submit', bloquearEnvio, true);
                activo = null;
                // Si el recorrido arrancó sin un control enfocado (por ?recorrido=) o el control ya no se ve, el foco vuelve al botón de ayuda.
                var destino = origen && origen !== document.body && document.contains(origen) && visible(origen) ? origen : document.getElementById('btn-ayuda');
                if (destino && typeof destino.focus === 'function') destino.focus();
            }
        });
        activo.drive();
    }

    document.addEventListener('erp-recorrido:iniciar', function (e) {
        iniciar(e.detail && e.detail.clave);
    });

    // Desde el centro de ayuda: /Pantalla?recorrido=<clave>. Se quita el parámetro para que recargar no lo repita.
    var url = new URL(window.location.href);
    var pedido = url.searchParams.get('recorrido');
    if (pedido) {
        url.searchParams.delete('recorrido');
        history.replaceState(history.state, '', url.pathname + url.search + url.hash);
        // Después de que la pantalla termine de armarse (asistentes y paneles que se muestran por JS).
        window.addEventListener('load', function () { setTimeout(function () { iniciar(pedido); }, 150); });
    }
})();
