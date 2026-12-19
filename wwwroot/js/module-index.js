/**
 * module-index.js — Panel de filtros plegable de los Index de módulo (#btn-toggle-filtros / #filtros-body).
 */
(function () {
    'use strict';

    // ── Collapsible filter panel (shared — works on any index with btn-toggle-filtros / filtros-body) ──
    // data-expanded / data-hidden gobiernan el estilo; aria-expanded se mantiene igual para los lectores
    // de pantalla (P0-6: quedaba fijo en el valor inicial). Ningún script global lo reescribe.
    var btnToggle   = document.getElementById('btn-toggle-filtros');
    var filtrosBody = document.getElementById('filtros-body');
    // La animación la resuelve CSS (grid-template-rows en .filter-panel-erp__body): acá
    // sólo se alterna el estado.
    if (btnToggle && filtrosBody) {
        var aplicarEstado = function (expandido) {
            var valor = expandido ? 'true' : 'false';
            btnToggle.setAttribute('data-expanded', valor);
            btnToggle.setAttribute('aria-expanded', valor);
            filtrosBody.setAttribute('data-hidden', expandido ? 'false' : 'true');
        };
        btnToggle.setAttribute('aria-expanded', btnToggle.getAttribute('data-expanded') === 'true' ? 'true' : 'false');
        btnToggle.addEventListener('click', function (e) {
            e.stopPropagation();
            aplicarEstado(btnToggle.getAttribute('data-expanded') !== 'true');
        });
    }
})();
