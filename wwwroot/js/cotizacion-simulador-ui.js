// Cotizador: cantidad con − y + y ventanas (abrir, cerrar, teclado). Se carga antes de cotizacion-simulador.js, que usa openModal y closeModal.
(function () {
    'use strict';

    // Sin el cotizador en la página no hay nada que exponer: evita publicar globales
    // (openModal/closeModal/stepRow) en vistas que no los usan.
    if (!document.querySelector('[data-cotizacion-simulador]')) return;

    // ---- Steppers ----
    function stepRow(btn, d) { const inp = btn.parentElement.querySelector('input'); if (!inp) return; inp.value = Math.max(1, (parseInt(inp.value) || 1) + d); inp.dispatchEvent(new Event('input', { bubbles: true })); }
    window.stepRow = stepRow;

    // ---- Modals ----
    const MODAL_CREDITO = 'modal-confirmar-credito';
    const MODALES = ['modal-plan', 'modal-quitar-producto', 'modal-facturar-config', 'modal-confirmar-venta', MODAL_CREDITO];
    const abiertoDesde = {};
    // A dónde vuelve el foco si el disparador no puede recibirlo: «Quitar» se va con su producto (sigue el próximo o, sin
    // productos, el buscador), elegir desde el detalle del plan redibuja la tabla y «Cobrar ahora» se deshabilita mientras
    // consulta al servidor, así que al abrir el diálogo ya perdió el foco.
    const SIN_DISPARADOR = {
        'modal-quitar-producto': ['[data-cotizacion-eliminar-index]', '#cotizacion-producto-buscar'],
        'modal-plan': ['[data-cotizacion-elegir][aria-pressed="true"]', '[data-cotizacion-ver-excepcion]'],
        'modal-confirmar-venta': ['#cotizacion-continuar']
    };
    const abierto = id => { const el = document.getElementById(id); return el && !el.classList.contains('hidden') ? el : null; };
    // Controles alcanzables con Tab. De un grupo de radios sólo cuenta el elegido, que es donde para el navegador.
    const enfocables = el => [...el.querySelectorAll('a[href], button, input, select, textarea, summary, [tabindex]')]
        .filter(c => !c.disabled && c.tabIndex >= 0 && c.offsetParent && (c.type !== 'radio' || c.checked));
    function openModal(id) {
        const el = document.getElementById(id); if (!el) return;
        if (!abierto(id)) abiertoDesde[id] = document.activeElement;
        el.classList.remove('hidden'); document.body.style.overflow = 'hidden';
        // También al reabrirse el de crédito con el contrato ya generado: el botón que tenía el foco se oculta.
        // La tabla de alícuotas se recorre con Tab, pero el foco entra por un control.
        enfocables(el).find(c => !c.matches('[role="region"]'))?.focus();
    }
    function closeModal(id) {
        const el = document.getElementById(id); if (!el) return;
        el.classList.add('hidden'); document.body.style.overflow = '';
        if (!(id in abiertoDesde)) return;
        const desde = abiertoDesde[id]; delete abiertoDesde[id];
        // tabIndex < 0: el <body> o el contenedor principal, no un control.
        const destino = desde?.isConnected && desde.tabIndex >= 0 ? desde
            : (SIN_DISPARADOR[id] || []).map(q => document.querySelector(q)).find(Boolean);
        destino?.focus();
    }
    // Tab no sale del modal abierto. Un <dialog> nativo encima («Completar datos del cliente») ya contiene el foco.
    document.addEventListener('keydown', e => {
        if (e.key !== 'Tab' || document.querySelector('dialog:modal')) return;
        const modal = MODALES.map(abierto).find(Boolean);
        const lista = modal ? enfocables(modal) : [];
        if (!lista.length) return;
        const borde = e.shiftKey ? lista[0] : lista[lista.length - 1];
        if (modal.contains(document.activeElement) && document.activeElement !== borde) return;
        e.preventDefault();
        (e.shiftKey ? lista[lista.length - 1] : lista[0]).focus();
    });
    window.openModal = openModal; window.closeModal = closeModal;
    // Escape cierra. En los datos de la factura y en el crédito pasa por su botón «Cancelar», que además deshace lo que corresponde.
    const CANCELAR_POR_ID = { 'modal-facturar-config': 'cotizacion-facturar-cancelar', [MODAL_CREDITO]: 'cotizacion-credito-cancelar' };
    // Crédito: no se abandona mientras se genera el contrato o se confirma la venta (cotizacion-simulador.js deshabilita
    // el botón), y un Escape en «Completar datos del cliente» (<dialog> encima) cierra sólo ese diálogo.
    const creditoRetieneEscape = () => !!document.querySelector('#cotizacion-credito-generar:disabled, #cotizacion-credito-confirmar:disabled, dialog:modal');
    document.addEventListener('keydown', e => {
        if (e.key !== 'Escape') return;
        MODALES.forEach(id => {
            if (!abierto(id)) return;
            if (id === MODAL_CREDITO && creditoRetieneEscape()) return;
            const cancelarId = CANCELAR_POR_ID[id];
            const cancelarBtn = cancelarId && document.getElementById(cancelarId);
            if (cancelarBtn) cancelarBtn.click();
            else closeModal(id);
        });
    });
})();
