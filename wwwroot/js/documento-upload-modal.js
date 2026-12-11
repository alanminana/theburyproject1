/**
 * documento-upload-modal.js
 * Lógica del modal "Subir / Reemplazar Documento" en DocumentoCliente/Index_tw.
 */
(function () {
    'use strict';

    var modal        = document.getElementById('modal-upload-documento');
    var form         = document.getElementById('form-upload-modal');
    var submitLabel  = document.getElementById('btn-submit-upload-label');
    var titulo       = document.getElementById('modal-upload-titulo');
    var tituloCrumb  = document.getElementById('modal-upload-titulo-breadcrumb');
    var module       = window.TheBury && window.TheBury.DocumentoClienteModule;

    // Dropzone refs
    var dropZone        = document.getElementById('modal-dropZone');
    var archivoInput    = document.getElementById('modal-archivoInput');

    // Reemplazo refs
    var reemplazarInput = document.getElementById('modal-upload-reemplazar');
    var replaceIdInput  = document.getElementById('modal-upload-replaceId');
    var reemplAv        = document.getElementById('modal-upload-reemplazo-aviso');
    var reemplNombre    = document.getElementById('modal-upload-reemplazo-nombre');

    if (!modal || !form || !archivoInput || !module) return;

    var dropzone = module.initDropzone({
        zone: dropZone,
        input: archivoInput,
        content: document.getElementById('modal-dropZoneContent'),
        preview: document.getElementById('modal-filePreview'),
        name: document.getElementById('modal-fileName'),
        size: document.getElementById('modal-fileSize'),
        onSelect: function (file) {
            hideValidation();
            var message = module.errorDeArchivo(file);
            if (message) showValidation([{ campo: archivoInput, mensaje: message }]);
        }
    });

    // ── Abrir ────────────────────────────────────────────────
    function seleccionar(name, value) {
        var select = form.querySelector('select[name="' + name + '"]');
        if (select && value && Array.from(select.options).some(function (o) { return o.value === value; })) {
            select.value = value;
        }
    }

    // El servidor rechaza reemplazar el documento de otro cliente: las demás opciones quedan deshabilitadas.
    function fijarCliente(fijo) {
        var select = form.querySelector('select[name="ClienteId"]');
        if (!select) return;
        Array.from(select.options).forEach(function (o) {
            o.disabled = fijo && !!select.value && o.value !== select.value;
        });
    }

    function open(opts) {
        opts = opts || {};

        // Resetear formulario (con las opciones habilitadas, si no reset() elige el cliente del reemplazo anterior)
        fijarCliente(false);
        form.reset();
        dropzone.reset();
        hideValidation();

        var reemplazo = !!opts.replaceId;
        reemplazarInput.value = reemplazo ? 'true' : 'false';
        replaceIdInput.value = opts.replaceId || '';
        reemplAv.classList.toggle('hidden', !reemplazo);
        reemplAv.classList.toggle('flex', reemplazo);
        reemplNombre.textContent = reemplazo ? (opts.replaceNombre || 'documento existente') : '';
        titulo.textContent = reemplazo ? 'Reemplazar Documento' : 'Subir Documento';
        tituloCrumb.textContent = reemplazo ? 'Reemplazar' : 'Subir';
        submitLabel.textContent = titulo.textContent;

        // Al reemplazar, cliente y tipo salen del documento original (el servidor exige el mismo cliente).
        seleccionar('ClienteId', opts.clienteId);
        seleccionar('TipoDocumento', opts.tipo);
        fijarCliente(reemplazo);

        if (!modal.open) modal.showModal();
        // Al reemplazar, cliente y tipo ya están: lo que falta es el archivo.
        if (reemplazo) archivoInput.focus();
    }

    // ── Validación ───────────────────────────────────────────
    function showValidation(errores) {
        var box = document.getElementById('modal-upload-validation');
        var msg = document.getElementById('modal-upload-validation-text');
        msg.textContent = errores.map(function (e) { return e.mensaje; }).join('. ');
        box.classList.remove('hidden');
        box.classList.add('flex');

        errores.forEach(function (e) {
            e.campo.setAttribute('aria-invalid', 'true');
            e.campo.setAttribute('aria-describedby', 'modal-upload-validation-text');
            if (e.campo === archivoInput) dropZone.classList.add('border-red-500', 'bg-red-500/5');
        });
    }

    function hideValidation() {
        var box = document.getElementById('modal-upload-validation');
        box.classList.add('hidden');
        box.classList.remove('flex');
        dropZone.classList.remove('border-red-500', 'bg-red-500/5');
        form.querySelectorAll('[aria-invalid]').forEach(function (campo) {
            campo.removeAttribute('aria-invalid');
            campo.removeAttribute('aria-describedby');
        });
    }

    // ── Submit ───────────────────────────────────────────────
    // El anti doble envío lo pone data-prevent-double-submit (shared-ui.js), que respeta preventDefault().
    form.addEventListener('submit', function (e) {
        hideValidation();

        var errors = [];

        var clienteEl = form.querySelector('select[name="ClienteId"]');
        if (clienteEl && !clienteEl.value) errors.push({ campo: clienteEl, mensaje: 'El cliente es obligatorio' });

        var tipoEl = form.querySelector('[name="TipoDocumento"]');
        if (tipoEl && !tipoEl.value) errors.push({ campo: tipoEl, mensaje: 'El tipo de documento es obligatorio' });

        var errorArchivo = module.errorDeArchivo(archivoInput.files && archivoInput.files[0]);
        if (errorArchivo) errors.push({ campo: archivoInput, mensaje: errorArchivo });

        if (errors.length) {
            e.preventDefault();
            showValidation(errors);
            errors[0].campo.focus();
            return;
        }

        submitLabel.textContent = reemplazarInput.value === 'true' ? 'Reemplazando...' : 'Subiendo...';
    });

    // ── Eventos ──────────────────────────────────────────────
    document.addEventListener('click', function (e) {
        if (e.target.closest('[data-documento-open-upload]')) {
            open();
            return;
        }

        var btn = e.target.closest('[data-documento-replace]');
        if (!btn) return;
        e.preventDefault();
        open({
            replaceId:     btn.dataset.documentoReplaceId,
            replaceNombre: btn.dataset.documentoReplaceNombre,
            clienteId:     btn.dataset.documentoReplaceCliente,
            tipo:          btn.dataset.documentoReplaceTipo
        });
    });
})();
