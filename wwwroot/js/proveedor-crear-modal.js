/**
 * proveedor-crear-modal.js  –  Panel de alta de Proveedor (<dialog> lateral de _ProveedorModales)
 *
 * Expone:
 *   ProveedorCrearModal.open(opciones?)   opciones.seccion: abre con esa sección a la vista (contacto, direccion, productos)
 *   ProveedorCrearModal.close()   (pide confirmación si hay cambios sin guardar)
 *   ProveedorCrearModal.submit()
 */
const ProveedorCrearModal = (() => {
    const base = window.TheBury.createProveedorModal({
        modalId: 'modal-crear-proveedor',
        formId: 'form-crear-proveedor',
        summaryId: 'proveedor-validation-summary',
        listId: 'proveedor-error-list',
        url: '/Proveedor/CreateAjax',
        // Un error en un campo de un plegable cerrado: se abre para que se vea junto al campo.
        mostrarCampos: invalidos => window.TheBury.ProveedorModule?.mostrarCampos(invalidos)
    });

    function resetForm() {
        const form = base.form();
        form.reset();
        base.clearErrors();
        // reset() no dispara «input»: sin esto, la ayuda del CUIT conservaría el aviso del proveedor anterior.
        base.refreshCuitAdvice(form.querySelector('[name="Cuit"]'));
        // Un proveedor nuevo arranca activo: en el alta, Activo es un campo oculto con true (reset() lo conserva). Si la casilla
        // volviera al alta, arranca marcada.
        const activo = form.querySelector('input[type="checkbox"][name="Activo"]');
        if (activo) activo.checked = true;
        const picker = form.querySelector('.proveedor-product-picker');
        if (picker && picker._picker) picker._picker.reset();
        // Dirección, Qué le compramos y Más datos arrancan cerrados, cada uno diciendo qué tiene.
        window.TheBury.ProveedorModule?.prepararPlegables(form);
    }

    function open(opciones) {
        if (!base.modal()) return;
        resetForm();
        base.setBusy(false);
        base.show();
        base.takeSnapshot();
        const modulo = window.TheBury.ProveedorModule;
        // Con el panel a la vista se puede medir cuánto entra en el resumen de cada plegable.
        modulo?.resumirPlegables(base.form());
        if (opciones && opciones.seccion) modulo?.abrirSeccion(base.form(), opciones.seccion);
    }

    return { open, close: base.requestClose, submit: base.submit };
})();
