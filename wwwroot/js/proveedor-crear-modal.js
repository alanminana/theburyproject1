/**
 * proveedor-crear-modal.js  –  Drawer de alta de Proveedor
 *
 * Expone:
 *   ProveedorCrearModal.open()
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
        // Un proveedor nuevo arranca activo.
        const activo = form.querySelector('input[name="Activo"]');
        if (activo) activo.checked = true;
        const picker = form.querySelector('.proveedor-product-picker');
        if (picker && picker._picker) picker._picker.reset();
        // Dirección, Qué le compramos y Más datos arrancan cerrados, cada uno diciendo qué tiene.
        window.TheBury.ProveedorModule?.prepararPlegables(form);
    }

    function open() {
        if (!base.modal()) return;
        resetForm();
        base.setBusy(false);
        base.show();
        base.takeSnapshot();
    }

    return { open, close: base.requestClose, submit: base.submit };
})();
