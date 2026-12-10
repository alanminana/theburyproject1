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

    function initClearFilters(root) {
        var scope = root || document;
        var form = scope.querySelector('[data-documento-filter-form]') || scope.getElementById('filterForm');
        var button = scope.querySelector('[data-documento-clear-filters]') || scope.getElementById('btnLimpiar');

        if (!form || !button || button.dataset.documentoBound === 'true') return;

        button.dataset.documentoBound = 'true';
        button.addEventListener('click', function () {
            form.querySelectorAll('select').forEach(function (select) {
                select.value = '';
            });

            form.querySelectorAll('input[type="checkbox"]').forEach(function (checkbox) {
                checkbox.checked = false;
            });

            form.submit();
        });
    }

    function initCommon(root) {
        initAutoDismissToasts();
        initScrollAffordance(root);
    }

    module.initCommon = initCommon;
    module.initIndex = function (root) {
        initCommon(root);
        initClearFilters(root);
    };
    module.initDetails = initCommon;
    module.initUpload = initCommon;

    window.TheBury.DocumentoClienteModule = module;
})();
