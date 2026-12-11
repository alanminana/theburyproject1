document.addEventListener('DOMContentLoaded', function () {
    const module = window.TheBury && window.TheBury.DocumentoClienteModule;
    if (module && typeof module.initUpload === 'function') {
        module.initUpload(document);
    }

    const form = document.querySelector('[data-documento-upload-form]') || document.getElementById('uploadForm');
    const archivoInput = document.getElementById('archivoInput');
    const dropZone = document.getElementById('dropZone');
    const dropZoneContent = document.getElementById('dropZoneContent');
    const filePreview = document.getElementById('filePreview');
    const fileNameEl = document.getElementById('fileName');
    const fileSizeEl = document.getElementById('fileSize');

    if (!archivoInput) return;

    function setArchivoError(message) {
        let errorEl = document.getElementById('archivoInput-error');
        if (!errorEl) {
            errorEl = document.createElement('p');
            errorEl.id = 'archivoInput-error';
            errorEl.className = 'mt-1 text-xs text-red-500 field-validation-error';
            dropZone.insertAdjacentElement('afterend', errorEl);
        }

        errorEl.textContent = message;
        errorEl.classList.remove('hidden');
        dropZone.classList.add('border-red-500', 'bg-red-500/5');
        archivoInput.setAttribute('aria-invalid', 'true');
        // jQuery Validate borra aria-invalid al perder el foco: la descripción mantiene el aviso asociado.
        archivoInput.setAttribute('aria-describedby', errorEl.id);
    }

    function clearArchivoError() {
        const errorEl = document.getElementById('archivoInput-error');
        if (errorEl) {
            errorEl.textContent = '';
            errorEl.classList.add('hidden');
        }

        dropZone.classList.remove('border-red-500', 'bg-red-500/5');
        archivoInput.removeAttribute('aria-invalid');
        archivoInput.removeAttribute('aria-describedby');
    }

    module.initDropzone({
        zone: dropZone,
        input: archivoInput,
        content: dropZoneContent,
        preview: filePreview,
        name: fileNameEl,
        size: fileSizeEl,
        onSelect: function (file) {
            const message = module.errorDeArchivo(file);
            if (message) setArchivoError(message);
            else clearArchivoError();
        }
    });

    // Pre-select TipoDocumento when the page receives an initial type from the server.
    var tipoParam = form ? form.getAttribute('data-documento-initial-tipo') : null;
    if (tipoParam) {
        var tipoSelect = document.getElementById('TipoDocumento');
        if (tipoSelect) {
            for (var i = 0; i < tipoSelect.options.length; i++) {
                if (tipoSelect.options[i].value === tipoParam) {
                    tipoSelect.value = tipoParam;
                    break;
                }
            }
        }
    }

    if (form) {
        form.addEventListener('submit', function (event) {
            const message = module.errorDeArchivo(archivoInput.files && archivoInput.files[0]);
            if (message) {
                event.preventDefault();
                setArchivoError(message);
                dropZone.scrollIntoView({ block: 'center' });
                archivoInput.focus();
            }
        });
    }

    // Hide empty validation summary
    var summary = document.querySelector('.hidden-when-empty');
    if (summary && summary.querySelector('ul') && summary.querySelectorAll('li').length === 0) {
        summary.style.display = 'none';
    }
});
