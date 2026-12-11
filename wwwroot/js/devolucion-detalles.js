/*
 * devolucion-detalles.js — estado accesible de los paneles Rechazar / Cancelar de Devolucion/Detalles.
 * La apertura y el cierre los hace csp-actions.js (data-action="toggle-hide"), que escucha en document y se carga antes:
 * acá solo se refleja el resultado en aria-expanded y se lleva el foco al motivo del panel recién abierto.
 * Escape dentro de un panel lo cierra con su propio botón y devuelve el foco a ese botón.
 */
(function () {
    'use strict';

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
