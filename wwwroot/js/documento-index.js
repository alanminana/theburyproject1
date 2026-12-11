document.addEventListener('DOMContentLoaded', function () {
    var module = window.TheBury && window.TheBury.DocumentoClienteModule;
    if (!module || typeof module.initIndex !== 'function') return;

    module.initIndex(document);
});

// Diálogos de DocumentoCliente (<dialog> nativo: foco, Esc y retorno del foco los resuelve el navegador).
(function () {
    'use strict';
    var presionadoEnFondo = null;

    function abrirCliente(origen) {
        var id = origen.getAttribute('data-documento-abrir-cliente');
        var dialogo = document.getElementById('modal-cliente-' + id);
        if (!dialogo || dialogo.open) return;

        // Si se abrió con click en la fila, el foco vuelve al botón "Ver documentos" al cerrar.
        var boton = origen.matches('button') ? origen : origen.querySelector('button[data-documento-abrir-cliente]');
        if (boton) boton.focus();
        dialogo.showModal();
    }

    // Esc: en WebKit un <select> enfocado puede quedarse con la tecla y el <dialog> no recibe "cancel" (con o sin
    // apilado; se reproduce con la carga, que abre con el foco en Cliente). Se cierra el diálogo que tiene el foco;
    // el confirmador global (solo botones, no le pasa) corta la propagación antes y conserva su propio manejo.
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape' || e.defaultPrevented || e.isComposing || !(e.target instanceof Element)) return;
        var dialogo = e.target.closest('dialog.documento-dialog[open]');
        if (!dialogo) return;
        e.preventDefault();
        dialogo.close();
    });

    document.addEventListener('pointerdown', function (e) {
        presionadoEnFondo = e.target;
    });

    document.addEventListener('click', function (e) {
        if (!(e.target instanceof Element)) return;

        // Fondo: el panel cubre todo el <dialog>, así que el propio elemento es el backdrop. e.detail > 1: el
        // segundo click de un doble click sobre la fila no cierra lo que abrió el primero.
        if (e.target.matches('dialog.documento-dialog')) {
            if (e.detail <= 1 && presionadoEnFondo === e.target) e.target.close();
            return;
        }

        var cerrar = e.target.closest('[data-documento-cerrar]');
        if (cerrar) {
            cerrar.closest('dialog').close();
            return;
        }

        var abrir = e.target.closest('[data-documento-abrir-cliente]');
        if (abrir) abrirCliente(abrir);
    });
})();
