(function () {
    window.TheBury = window.TheBury || {};

    var module = window.TheBury.DocumentoClienteModule || {};

    function initAutoDismissToasts() {
        if (window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
            window.TheBury.autoDismissToasts();
        }
    }

    function initScrollAffordance(root) {
        if (!window.TheBury || typeof window.TheBury.initHorizontalScrollAffordance !== 'function') return;

        (root || document).querySelectorAll('[data-oc-scroll]').forEach(function (element) {
            window.TheBury.initHorizontalScrollAffordance(element);
        });
    }

    // Mismo tope que anuncia la pantalla; el servidor sigue siendo quien valida tipo y contenido.
    var MAX_BYTES = 5 * 1024 * 1024;

    function errorDeArchivo(file) {
        if (!file) return 'Debe seleccionar un archivo';
        if (file.size === 0) return 'El archivo seleccionado está vacío';
        if (file.size > MAX_BYTES) return 'El archivo supera el máximo de 5 MB';
        // Arrastrar saltea el accept del input: se avisa sin viaje al servidor lo que este igualmente rechaza.
        if (!/\.(pdf|jpe?g|png|docx?)$/i.test(file.name)) return 'Formato no permitido: usá PDF, JPG o PNG';
        return '';
    }

    // Zona de arrastre compartida por la página de carga y el diálogo del listado.
    function initDropzone(refs) {
        var zone = refs.zone;
        var input = refs.input;

        function reset() {
            refs.content.classList.remove('hidden');
            refs.preview.classList.add('hidden');
            zone.classList.remove('border-primary', 'bg-primary/5');
        }

        function show(file) {
            var mb = file.size / (1024 * 1024);
            refs.name.textContent = file.name;
            refs.size.textContent = mb >= 1 ? mb.toFixed(2) + ' MB' : (file.size / 1024).toFixed(2) + ' KB';
            refs.content.classList.add('hidden');
            refs.preview.classList.remove('hidden');
        }

        function seleccionar() {
            var file = input.files && input.files[0];
            if (!file) { reset(); return; }
            show(file);
            if (refs.onSelect) refs.onSelect(file);
        }

        input.addEventListener('change', seleccionar);
        zone.addEventListener('dragover', function (e) {
            e.preventDefault();
            zone.classList.add('border-primary', 'bg-primary/5');
        });
        zone.addEventListener('dragleave', function () {
            zone.classList.remove('border-primary', 'bg-primary/5');
        });
        zone.addEventListener('drop', function (e) {
            e.preventDefault();
            zone.classList.remove('border-primary', 'bg-primary/5');
            if (e.dataTransfer.files && e.dataTransfer.files[0]) {
                input.files = e.dataTransfer.files;
                seleccionar();
            }
        });

        return { reset: reset };
    }

    function initCommon(root) {
        initAutoDismissToasts();
        initScrollAffordance(root);
    }

    module.initCommon = initCommon;
    module.initDropzone = initDropzone;
    module.errorDeArchivo = errorDeArchivo;
    module.initIndex = initCommon;
    module.initDetails = initCommon;
    module.initUpload = initCommon;

    window.TheBury.DocumentoClienteModule = module;
})();
