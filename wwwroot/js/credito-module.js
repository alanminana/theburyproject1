/* credito-module.js — helpers locales para Credito */

(function (window, document) {
    'use strict';

    var TheBury = window.TheBury = window.TheBury || {};

    function initSharedUi() {
        if (typeof TheBury.autoDismissToasts === 'function') {
            TheBury.autoDismissToasts();
        }
    }

    function initScrollAffordance(scope) {
        var root = scope || document;

        if (typeof TheBury.initHorizontalScrollAffordance === 'function') {
            root.querySelectorAll('[data-oc-scroll]').forEach(function (scrollRoot) {
                var instance = TheBury.initHorizontalScrollAffordance(scrollRoot);
                if (instance && typeof instance.update === 'function') {
                    instance.update();
                }
            });
        }

        root.querySelectorAll('[data-oc-scroll-region]').forEach(function (region) {
            region.dispatchEvent(new Event('scroll'));
        });
    }

    function refreshScrollAffordance(scope) {
        window.requestAnimationFrame(function () {
            window.requestAnimationFrame(function () {
                initScrollAffordance(scope);
            });
        });
    }

    function parseJsonScript(selector, fallback) {
        var script = document.querySelector(selector);
        if (!script) {
            return fallback;
        }

        try {
            return JSON.parse(script.textContent || '');
        } catch (error) {
            return fallback;
        }
    }

    // Compartida entre credito-pagar-cuota.js y credito-adelanto.js: ambos formatean
    // la fecha comercial (ISO -> dd/mm/yyyy) devuelta por el preview del servidor.
    function formatearFechaIso(valor) {
        var partes = String(valor || '').split('-');
        return partes.length === 3 ? partes[2] + '/' + partes[1] + '/' + partes[0] : valor;
    }

    // Compartida entre credito-pagar-cuota.js y credito-adelanto.js: ambos leen el
    // mismo formato de error (message / ModelState errors) que devuelve el preview.
    function mensajeError(payload, fallback) {
        if (payload && payload.message) return payload.message;
        if (payload && payload.errors) {
            var claves = Object.keys(payload.errors);
            if (claves.length && payload.errors[claves[0]].length) return payload.errors[claves[0]][0];
        }
        return fallback;
    }

    // DEF-26, compartidas entre cobro y adelanto. Relee la pantalla (GET, sin reenviar nada); el <template> deja el HTML
    // inerte, así sus <style> no chocan con la CSP. Devuelve null si no se pudo o si hubo una redirección.
    async function releerPantalla(url, signal) {
        var respuesta = await fetch(url, { credentials: 'same-origin', signal: signal });
        if (!respuesta.ok || respuesta.redirected) return null;
        var plantilla = document.createElement('template');
        plantilla.innerHTML = await respuesta.text();
        return plantilla.content;
    }

    // Los importes previsualizados dejan de valer cuando cambió la cuota.
    function limpiarPreview(root) {
        root.querySelectorAll('[data-preview-field]').forEach(function (campo) {
            if (campo.getAttribute('data-preview-field') !== 'etiquetaAjusteMedioPago') campo.textContent = '—';
        });
    }

    function initGaranteToggle() {
        var toggle = document.getElementById('requiere-garante-toggle');
        var garanteField = document.getElementById('garante-field');
        var garanteToggleCard = document.getElementById('garante-toggle');
        if (!toggle || !garanteField) return;

        function syncVisibility() {
            garanteField.style.display = toggle.checked ? '' : 'none';
            if (garanteToggleCard) {
                garanteToggleCard.classList.toggle('is-sel', toggle.checked);
            }
        }

        toggle.addEventListener('change', syncVisibility);
        syncVisibility();
    }

    TheBury.CreditoModule = {
        formatearFechaIso: formatearFechaIso,
        initGaranteToggle: initGaranteToggle,
        initSharedUi: initSharedUi,
        initScrollAffordance: initScrollAffordance,
        limpiarPreview: limpiarPreview,
        mensajeError: mensajeError,
        parseJsonScript: parseJsonScript,
        refreshScrollAffordance: refreshScrollAffordance,
        releerPantalla: releerPantalla
    };
})(window, document);
