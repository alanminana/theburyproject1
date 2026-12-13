/*
 * devolucion-detalles.js — estado accesible de los paneles Rechazar / Cancelar de Devolucion/Detalles.
 * La apertura y el cierre los hace csp-actions.js (data-action="toggle-hide"), que escucha en document y se carga antes:
 * acá solo se refleja el resultado en aria-expanded y se lleva el foco al motivo del panel recién abierto.
 * Escape dentro de un panel lo cierra con su propio botón y devuelve el foco a ese botón.
 * Al volver de un rechazo del servidor, reabre el plegable (RMA o comprobante fiscal) desde el que se envió.
 */
(function () {
    'use strict';

    // El servidor rechaza con una redirección y el navegador conserva el fragmento de la acción del formulario: así se sabe
    // qué plegable lo envió. El aviso pasa al lado del formulario y el foco a su primer campo, que lo lee como descripción.
    var aviso = document.getElementById('devolucion-error');
    var formulario = aviso && location.hash ? document.getElementById(location.hash.slice(1)) : null;
    var plegable = formulario ? formulario.closest('details') : null;
    if (plegable) {
        var primero = formulario.querySelector('select, textarea, input:not([type="hidden"])');
        plegable.open = true;
        // Adentro del formulario: es el destino del fragmento, y Firefox y WebKit vuelven a desplazarse a él después de load.
        aviso.classList.add('col-span-2');
        formulario.prepend(aviso);
        primero.setAttribute('aria-describedby', aviso.id);
        // Recién con la carga terminada: antes, el navegador va al fragmento de la URL y le quita el foco al campo.
        window.addEventListener('load', function () {
            primero.focus();
            aviso.scrollIntoView({ block: 'nearest' });
        });
    }

    var botones = document.querySelectorAll('[data-action="toggle-hide"][aria-controls]');

    document.addEventListener('click', function (ev) {
        var disparador = ev.target.closest('[data-action="toggle-hide"][aria-controls]');
        if (!disparador) return;
        botones.forEach(function (boton) {
            var panel = document.getElementById(boton.getAttribute('aria-controls'));
            boton.setAttribute('aria-expanded', String(!!panel && !panel.classList.contains('hidden')));
        });
        if (disparador.getAttribute('aria-expanded') !== 'true') return;
        var campo = document.getElementById(disparador.getAttribute('aria-controls')).querySelector('input[name="motivo"]');
        if (campo) campo.focus();
    });

    document.addEventListener('keydown', function (ev) {
        if (ev.key !== 'Escape' || ev.defaultPrevented) return;
        botones.forEach(function (boton) {
            var panel = document.getElementById(boton.getAttribute('aria-controls'));
            if (!panel || !panel.contains(ev.target)) return;
            boton.click();
            boton.focus();
        });
    });
})();
