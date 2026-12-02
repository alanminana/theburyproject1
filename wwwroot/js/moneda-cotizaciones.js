/* Moneda y cotizaciones: evita el doble envío. La validación y los permisos son del servidor. */
(function () {
    'use strict';

    document.querySelectorAll('form[data-moneda-envio-unico]').forEach(function (form) {
        form.addEventListener('submit', function (ev) {
            if (form.dataset.enviando === '1') {
                ev.preventDefault();
                return;
            }
            if (ev.defaultPrevented) return;
            form.dataset.enviando = '1';
            var boton = form.querySelector('button[type="submit"]');
            if (boton) boton.setAttribute('aria-disabled', 'true');
        });
    });

    // Al volver con "atrás" desde la caché del navegador, el formulario debe poder enviarse otra vez.
    window.addEventListener('pageshow', function () {
        document.querySelectorAll('form[data-moneda-envio-unico]').forEach(function (form) {
            delete form.dataset.enviando;
            var boton = form.querySelector('button[type="submit"]');
            if (boton) boton.removeAttribute('aria-disabled');
        });
    });
})();
