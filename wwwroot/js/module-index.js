/**
 * module-index.js — Shared logic for module index pages (filters, pagination, tables).
 */
(function () {
    'use strict';

    // ── Filter form helpers ──
    var filterForm = document.getElementById('filterForm');
    var btnLimpiar = document.getElementById('btnLimpiar');

    if (btnLimpiar && filterForm) {
        btnLimpiar.addEventListener('click', function () {
            var inputs = filterForm.querySelectorAll('input, select');
            for (var i = 0; i < inputs.length; i++) {
                var el = inputs[i];
                if (el.type === 'hidden') continue;
                if (el.tagName === 'SELECT') { el.selectedIndex = 0; }
                else { el.value = ''; }
            }
            filterForm.submit();
        });
    }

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

    // ── Delete confirmation ──
    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-delete-url]');
        if (!btn) return;
        e.preventDefault();
        var nombre = btn.getAttribute('data-nombre') || 'este registro';
        var deleteUrl = btn.getAttribute('data-delete-url');
        if (!deleteUrl) return;

        if (window.TheBury && typeof window.TheBury.confirmAction === 'function') {
            window.TheBury.confirmAction(
                '¿Estás seguro de eliminar "' + nombre + '"? Esta acción no se puede deshacer.',
                function () { window.location.href = deleteUrl; }
            );
        }
    });
})();
