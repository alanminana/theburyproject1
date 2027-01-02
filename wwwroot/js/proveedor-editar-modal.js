/**
 * proveedor-editar-modal.js  –  Panel de edición de Proveedor (<dialog> lateral de _ProveedorModales)
 *
 * Expone:
 *   ProveedorEditarModal.open(id, opciones?)   opciones.seccion: abre con esa sección a la vista (contacto, direccion,
 *                                              productos), cuando ya cargaron los datos
 *   ProveedorEditarModal.close()   (pide confirmación si hay cambios sin guardar)
 *   ProveedorEditarModal.submit()
 */
const ProveedorEditarModal = (() => {
    const base = window.TheBury.createProveedorModal({
        modalId: 'modal-editar-proveedor',
        formId: 'form-editar-proveedor',
        summaryId: 'edit-validation-summary',
        listId: 'edit-error-list',
        url: '/Proveedor/EditAjax',
        // Un error en un campo de un plegable cerrado: se abre para que se vea junto al campo.
        mostrarCampos: invalidos => window.TheBury.ProveedorModule?.mostrarCampos(invalidos)
    });

    const loading = () => document.getElementById('edit-loading-overlay');

    function setField(name, value) {
        const el = base.form().querySelector(`[name="${name}"]`);
        if (!el) return;
        if (el.type === 'checkbox') {
            el.checked = !!value;
        } else if (el.tagName === 'SELECT') {
            // Una provincia guardada que no está en la lista oficial se conserva como opción en lugar de borrarse.
            window.TheBury?.asegurarOpcion?.(el, value ?? '');
            el.value = value ?? '';
        } else {
            el.value = value ?? '';
        }
    }

    function checkGroup(name, ids) {
        const selected = new Set((ids || []).map(String));
        base.form().querySelectorAll(`input[type="checkbox"][name="${name}"]`).forEach(box => {
            box.checked = selected.has(box.value);
        });
    }

    function populate(data) {
        setField('Id', data.id);
        setField('RowVersion', data.rowVersion);
        setField('Cuit', data.cuit);
        setField('RazonSocial', data.razonSocial);
        setField('NombreFantasia', data.nombreFantasia);
        setField('Email', data.email);
        setField('Telefono', data.telefono);
        setField('Contacto', data.contacto);
        setField('Direccion', data.direccion);
        setField('Ciudad', data.ciudad);
        setField('Provincia', data.provincia);
        setField('CodigoPostal', data.codigoPostal);
        setField('Aclaraciones', data.aclaraciones);
        setField('Activo', data.activo);
        // EditAjax reemplaza todas las asociaciones con lo que el formulario envía: por eso el drawer
        // carga y devuelve productos, categorías y marcas; si faltara alguno, se borrarían al guardar.
        checkGroup('CategoriasSeleccionadas', data.categoriasSeleccionadas);
        checkGroup('MarcasSeleccionadas', data.marcasSeleccionadas);
        base.refreshCounts();
        base.refreshCuitAdvice(base.form().querySelector('[name="Cuit"]'));
        const picker = base.form().querySelector('.proveedor-product-picker');
        if (!picker || !picker._picker) {
            // Sin el selector inicializado el formulario no enviaría los productos y se borrarían al guardar.
            throw new Error('No se pudo preparar el selector de productos. Recargá la página e intentá de nuevo.');
        }
        picker._picker.preload(data.productosSeleccionados || []);
        // Cada plegable cerrado dice lo que ya tiene cargado el proveedor.
        window.TheBury.ProveedorModule?.resumirPlegables(base.form());
    }

    async function open(id, opciones) {
        if (!base.modal()) return;

        base.clearErrors();
        base.form().reset();
        const picker = base.form().querySelector('.proveedor-product-picker');
        if (picker && picker._picker) picker._picker.reset();
        window.TheBury.ProveedorModule?.prepararPlegables(base.form());

        base.show();
        loading().hidden = false;
        // Hasta tener los datos cargados no se puede guardar: un formulario vacío pisaría el proveedor.
        base.setLocked(true);
        let loaded = false;

        try {
            const res = await fetch(`/Proveedor/GetEditData/${id}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            const json = await base.readJson(res);

            if (json.success) {
                populate(json.data);
                loaded = true;
            } else {
                base.showErrors(json.errors || { '': ['No se pudo cargar el proveedor.'] });
            }
        } catch (error) {
            base.showErrors({ '': [base.describeFailure(error)] });
        } finally {
            loading().hidden = true;
            base.takeSnapshot();
            if (loaded) {
                base.setLocked(false);
                // La sección pedida (la dirección desde Calidad de datos, los productos desde la ficha), con sus datos ya cargados.
                if (opciones && opciones.seccion) window.TheBury.ProveedorModule?.abrirSeccion(base.form(), opciones.seccion);
            }
        }
    }

    return { open, close: base.requestClose, submit: base.submit };
})();
