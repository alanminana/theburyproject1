/*
 * Fase 4.8: moneda de VISUALIZACIÓN. Con la preferencia «USD» del usuario, muestra los importes en pesos de las pantallas de
 * consulta como su equivalente en dólares. Es solo presentación: no cambia ningún dato, valor enviado ni la moneda de las
 * operaciones.
 *
 * Reglas (docs/dolarizacion/fase-4-8-multimoneda.md):
 *  - Solo se convierten textos con formato de pesos «$ 1.234,56» dentro de [data-moneda-raiz]. Lo que ya está en dólares
 *    («US$ …») no se toca.
 *  - No se convierte: formularios que guardan (form[method=post]), campos, [data-moneda-fija] (cotizaciones, moneda comercial,
 *    lo cobrado), [data-moneda-operacion] y los importes precedidos por palabras de cotización («cotización», «dólar»,
 *    «oficial», «tipo de cambio»): un precio del dólar no se convierte a dólares.
 *  - Fase 4.9: se convierte SOLO lo que declara con qué cotización hacerlo (nunca se asume la vigente para un importe ya ocurrido):
 *      · data-moneda-cotizacion="<valor>": la cotización de la operación (preserva lo histórico); vacía = queda en pesos.
 *      · pantallas de precios del catálogo: la cotización APLICADA a los precios.
 *      · data-moneda-convertible="vigente": la vigente del encabezado, solo para importes que todavía no ocurrieron (estimaciones).
 *    Todo lo demás (movimientos de caja, cobros, deudas, facturas, IVA, reportes históricos, cotizaciones) queda en pesos.
 *  - El importe original en pesos y la cotización usada quedan en el título y en texto para lectores de pantalla.
 */
(function () {
    'use strict';

    var config = document.getElementById('moneda-visualizacion-config');
    if (!config || config.dataset.moneda !== 'USD') return;

    var cotizacionGlobal = parseFloat(config.dataset.cotizacion);
    if (!(cotizacionGlobal > 0)) return;
    var fechaGlobal = config.dataset.cotizacionFecha || '';
    var vigente = config.dataset.cotizacionVigente === 'true';
    // Precios del catálogo dolarizados: sus pesos corresponden a la cotización APLICADA a los precios, no a la vigente.
    var cotizacionPrecios = parseFloat(config.dataset.cotizacionPrecios);

    var raiz = document.querySelector('[data-moneda-raiz]');
    // Pantallas de cotizaciones y conversión (ya trabajan en las dos monedas): no se convierten.
    if (!raiz || raiz.getAttribute('data-moneda-pantalla') === 'fija') return;
    var pantallaDePrecios = raiz.getAttribute('data-moneda-precios') === 'true' && cotizacionPrecios > 0;

    var usd = new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'USD', minimumFractionDigits: 2, maximumFractionDigits: 2 });
    var ars = new Intl.NumberFormat('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    // «$ 1.234,56», «-$ 1.234», «$ -12,5», «$1.000». No precedido por letra ni «$» (excluye «US$» y «U$S»).
    var IMPORTE = /(?<![A-Za-z$\u00C0-\u017F])(-\s?)?\$[\s\u00A0]?(-[\s\u00A0]?)?(\d{1,3}(?:\.\d{3})+|\d+)(,\d+)?(?![\d.,]*\d)/g;
    var CONTEXTO_COTIZACION = /(cotizaci[oó]n|d[oó]lar|oficial|tipo de cambio|comprador|vendedor|\bblue\b|\bMEP\b)[^$]{0,25}$/i;
    var EXCLUIDOS = 'script,style,textarea,input,select,option,code,pre,noscript,template,' +
        '[data-moneda-fija]:not([data-moneda-fija="false"]),[data-moneda-operacion],form[method="post" i],[contenteditable="true"],.importe-usd';

    function cotizacionDe(elemento) {
        var cont = elemento.closest('[data-moneda-cotizacion]');
        if (!cont) {
            if (pantallaDePrecios) return { valor: cotizacionPrecios, propia: false, precios: true };
            if (elemento.closest('[data-moneda-convertible="vigente"]')) return { valor: cotizacionGlobal, propia: false };
            return undefined; // sin cotización declarada: el importe se deja en pesos, sin aviso
        }
        var v = parseFloat(String(cont.getAttribute('data-moneda-cotizacion')).replace(',', '.'));
        return v > 0 ? { valor: v, propia: true } : null;
    }

    function aNumero(m) {
        var negativo = !!(m[1] || m[2]);
        var n = parseFloat(m[3].replace(/\./g, '') + (m[4] ? '.' + m[4].slice(1) : ''));
        return negativo ? -n : n;
    }

    function convertirTexto(nodo) {
        var texto = nodo.nodeValue;
        if (!texto || texto.indexOf('$') < 0) return;
        var padre = nodo.parentElement;
        if (!padre || padre.closest(EXCLUIDOS)) return;

        IMPORTE.lastIndex = 0;
        var m, ultimo = 0, fragmento = null;
        while ((m = IMPORTE.exec(texto)) !== null) {
            var previo = texto.slice(Math.max(0, m.index - 60), m.index);
            if (CONTEXTO_COTIZACION.test(previo)) continue;
            var cot = cotizacionDe(padre);
            if (cot === undefined) continue;
            if (!cot) {
                // La operación no tiene cotización registrada: queda en pesos, y se explica por qué.
                if (!padre.title) padre.title = 'Operación sin cotización del dólar registrada: se muestra en pesos.';
                continue;
            }
            var pesos = aNumero(m);
            if (!isFinite(pesos)) continue;

            fragmento = fragmento || document.createDocumentFragment();
            fragmento.appendChild(document.createTextNode(texto.slice(ultimo, m.index)));
            var span = document.createElement('span');
            span.className = 'importe-usd';
            span.dataset.importeArs = String(pesos);
            var origen = cot.propia
                ? 'cotización de la operación $ ' + ars.format(cot.valor)
                : cot.precios
                ? 'cotización aplicada a los precios $ ' + ars.format(cot.valor)
                : 'dólar oficial comprador $ ' + ars.format(cot.valor) + (fechaGlobal ? ' del ' + fechaGlobal : '') + (vigente ? '' : ', desactualizado');
            var explicacion = 'Equivale a $ ' + ars.format(pesos) + ' (' + origen + ')';
            span.title = explicacion;
            span.textContent = usd.format(Math.round((pesos / cot.valor) * 100) / 100);
            var sr = document.createElement('span');
            sr.className = 'sr-only';
            sr.textContent = ' (' + explicacion + ')';
            span.appendChild(sr);
            fragmento.appendChild(span);
            ultimo = m.index + m[0].length;
        }
        if (!fragmento) return;
        fragmento.appendChild(document.createTextNode(texto.slice(ultimo)));
        nodo.parentNode.replaceChild(fragmento, nodo);
    }

    function recorrer(elemento) {
        if (elemento.nodeType === Node.TEXT_NODE) {
            convertirTexto(elemento);
            return;
        }
        if (elemento.nodeType !== Node.ELEMENT_NODE || elemento.closest(EXCLUIDOS)) return;
        var caminante = document.createTreeWalker(elemento, NodeFilter.SHOW_TEXT, {
            acceptNode: function (n) { return n.nodeValue && n.nodeValue.indexOf('$') >= 0 ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP; }
        });
        var nodos = [];
        while (caminante.nextNode()) nodos.push(caminante.currentNode);
        nodos.forEach(convertirTexto);
    }

    recorrer(raiz);

    // Contenido que se carga o recalcula después (tablas por AJAX, paneles, totales).
    var pendientes = new Set();
    var programado = false;
    new MutationObserver(function (mutaciones) {
        mutaciones.forEach(function (mu) {
            if (mu.type === 'characterData') pendientes.add(mu.target);
            mu.addedNodes.forEach(function (n) { pendientes.add(n); });
        });
        if (programado) return;
        programado = true;
        queueMicrotask(function () {
            programado = false;
            var lote = Array.from(pendientes);
            pendientes.clear();
            lote.forEach(function (n) { if (n.isConnected) recorrer(n); });
        });
    }).observe(raiz, { childList: true, subtree: true, characterData: true });
})();
