// catalogo-index.js — comportamiento común de las secciones de Inventario

// ── Acciones delegadas, avisos y desplazamiento horizontal (común a todas las secciones) ──
(function () {
    'use strict';

    var scrollAffordances = [];
    var catalogoModule = typeof CatalogoModule !== 'undefined' ? CatalogoModule : null;

    function getProductSelectionApi() {
        return catalogoModule && typeof catalogoModule.getProductSelectionApi === 'function'
            ? catalogoModule.getProductSelectionApi()
            : null;
    }

    function getModalApi(name) {
        return catalogoModule && typeof catalogoModule.getModalApi === 'function'
            ? catalogoModule.getModalApi(name)
            : null;
    }

    function openCatalogoModal(name, trigger) {
        if (name === 'precio-selection') {
            var selectionApi = getProductSelectionApi();
            var ids = selectionApi && typeof selectionApi.getIds === 'function'
                ? selectionApi.getIds()
                : [];
            var selectionPriceApi = getModalApi('precio');

            if (!selectionPriceApi) return;

            if (typeof selectionPriceApi.openWithSelection === 'function') {
                selectionPriceApi.openWithSelection(ids, trigger || null);
            } else if (typeof selectionPriceApi.open === 'function') {
                selectionPriceApi.open(trigger || null);
            }
            return;
        }

        var modalApi = getModalApi(name);
        if (!modalApi) return;

        if (typeof modalApi.open === 'function') {
            modalApi.open(trigger || null);
        }
    }

    function closeCatalogoModal(name) {
        var modalApi = getModalApi(name);
        if (modalApi && typeof modalApi.close === 'function') {
            modalApi.close();
        }
    }

    function runCatalogoAction(action) {
        var selectionApi = getProductSelectionApi();
        var precioApi = getModalApi('precio');
        var productoApi = getModalApi('producto');

        switch (action) {
            case 'clear-selection':
                if (selectionApi && typeof selectionApi.clearAll === 'function') {
                    selectionApi.clearAll();
                }
                break;
            case 'product-add-caracteristica':
                if (productoApi && typeof productoApi.addCaracteristica === 'function') {
                    productoApi.addCaracteristica();
                }
                break;
            case 'price-prev':
                if (precioApi && typeof precioApi.prevStep === 'function') {
                    precioApi.prevStep();
                }
                break;
            case 'price-next':
                if (precioApi && typeof precioApi.nextStep === 'function') {
                    precioApi.nextStep();
                }
                break;
            case 'price-apply':
                if (precioApi && typeof precioApi.apply === 'function') {
                    precioApi.apply();
                }
                break;
            default:
                break;
        }
    }

    function initDelegatedActions() {
        document.addEventListener('click', function (event) {
            var openTrigger = event.target.closest('[data-catalogo-modal-open]');
            if (openTrigger) {
                event.preventDefault();
                openCatalogoModal(openTrigger.getAttribute('data-catalogo-modal-open'), openTrigger);
                return;
            }

            var closeTrigger = event.target.closest('[data-catalogo-modal-close]');
            if (closeTrigger) {
                event.preventDefault();
                closeCatalogoModal(closeTrigger.getAttribute('data-catalogo-modal-close'));
                return;
            }

            var actionTrigger = event.target.closest('[data-catalogo-action]');
            if (actionTrigger) {
                event.preventDefault();
                runCatalogoAction(actionTrigger.getAttribute('data-catalogo-action'));
            }
        });
    }

    function initScrollAffordances() {
        if (!window.TheBury || typeof window.TheBury.initHorizontalScrollAffordance !== 'function') {
            return;
        }

        document.querySelectorAll('[data-oc-scroll]').forEach(function (root) {
            var instance = window.TheBury.initHorizontalScrollAffordance(root);
            if (instance) {
                scrollAffordances.push(instance);
            }
        });
    }

    function refreshScrollAffordances() {
        scrollAffordances.forEach(function (instance) {
            if (instance && typeof instance.update === 'function') {
                instance.update();
            }
        });
    }

    document.addEventListener(
        catalogoModule && catalogoModule.events ? catalogoModule.events.refreshScroll : 'catalogo:refresh-scroll',
        function () {
        window.requestAnimationFrame(function () {
            refreshScrollAffordances();
        });
    });

    // Los avisos del evento 'catalogo:toast' los muestra shared-ui.js (cargado en todo el layout).

    initDelegatedActions();
    initScrollAffordances();

    // «Categorías y marcas» es una sola pestaña: ?tab=marcas (y la vuelta tras guardar una marca) abre en la sección Marcas.
    var inicial = document.querySelector('[data-seccion-inicial]');
    var seccionInicial = inicial && document.getElementById(inicial.getAttribute('data-seccion-inicial'));
    if (seccionInicial) seccionInicial.scrollIntoView({ block: 'start' });

    if (window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
        window.TheBury.autoDismissToasts();
    }
})();
