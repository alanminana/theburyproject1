/* ERP-TABLE-CARDS-01 — acompana a css/erp-table-cards.css.
 *
 * Para cada <table data-erp-cards> copia a las celdas de cada fila la etiqueta
 * (data-label) y el rol (data-card) que declara el <th> de su columna, para que
 * el CSS pueda dibujar la fila como tarjeta. No mueve ni envuelve nodos: solo
 * escribe atributos, asi que no interfiere con otros scripts.
 * Decide cuando la tabla se ve como tarjetas (data-erp-tarjetas): siempre en
 * telefono y, en una pantalla mas ancha, cuando la tabla no entra en su lugar y
 * ese lugar es angosto (ANGOSTO). Asi una tabla con zoom de 200 % o en una tablet
 * no obliga a desplazarse de costado para llegar a sus botones; una tabla ancha de
 * escritorio, con su scroll horizontal, sigue igual.
 * Mientras se ve como tarjetas, restituye los roles ARIA de tabla que el navegador pierde.
 */
(function () {
    'use strict';

    var TABLE_ROLES = { TABLE: 'table', THEAD: 'rowgroup', TBODY: 'rowgroup', TFOOT: 'rowgroup', TR: 'row', TH: 'columnheader', TD: 'cell' };
    var mq = window.matchMedia('(max-width: 639.98px)');
    // Por encima de este ancho de su lugar, una tabla que no entra sigue siendo tabla (con su scroll horizontal).
    var ANGOSTO = 720;
    var tables = [];
    var vistas = new WeakSet();

    function labelOf(th) {
        var clone = th.cloneNode(true);
        Array.prototype.forEach.call(clone.querySelectorAll('.material-symbols-outlined, [data-sort-icon], [aria-hidden="true"], .sr-only, input, svg'), function (n) { n.remove(); });
        return (th.getAttribute('data-card-label') || clone.textContent).replace(/\s+/g, ' ').trim();
    }

    function roleOf(th, label) {
        var explicit = th.getAttribute('data-card');
        if (explicit) return explicit;
        if (th.querySelector('input[type="checkbox"]')) return 'select';
        if (/^acci[oó]n(es)?$/i.test(label)) return 'actions';
        return '';
    }

    function columnsOf(table) {
        var headRow = table.tHead && table.tHead.rows[0];
        if (!headRow) return [];
        return Array.prototype.map.call(headRow.cells, function (th) {
            var label = labelOf(th);
            return { label: label, role: roleOf(th, label) };
        });
    }

    function hasContent(td) {
        return td.textContent.trim() !== '' || !!td.querySelector('img, svg, input, button, a, select, textarea, .material-symbols-outlined');
    }

    function annotate(table) {
        var cols = columnsOf(table);
        if (!cols.length) return;
        var groups = Array.prototype.slice.call(table.tBodies).concat(table.tFoot ? [table.tFoot] : []);
        groups.forEach(function (tbody) {
            Array.prototype.forEach.call(tbody.rows, function (tr) {
                // Cada celda cae en la columna que le corresponde segun los colspan de las anteriores
                // (una fila de totales puede abarcar varias columnas y aun asi conservar las etiquetas del resto).
                var idx = 0;
                Array.prototype.forEach.call(tr.cells, function (td) {
                    var span = td.colSpan || 1;
                    var col = span === 1 ? cols[idx] : null;
                    idx += span;
                    if (!col) { td.setAttribute('data-card', 'span'); td.removeAttribute('data-label'); return; }
                    var role = hasContent(td) ? col.role : 'empty'; // una celda vacia no dibuja etiqueta ni separador
                    if (role) td.setAttribute('data-card', role); else td.removeAttribute('data-card');
                    var wantsLabel = col.label && !/^(title|actions|select)$/.test(role);
                    if (wantsLabel) { if (td.getAttribute('data-label') !== col.label) td.setAttribute('data-label', col.label); }
                    else td.removeAttribute('data-label');
                });
                if (idx !== cols.length) tr.setAttribute('data-card-full', ''); else tr.removeAttribute('data-card-full');
            });
        });
    }

    function setRoles(table, on) {
        var nodes = [table].concat(Array.prototype.slice.call(table.querySelectorAll('thead, tbody, tfoot, tr, th, td')));
        nodes.forEach(function (n) {
            if (on) n.setAttribute('role', TABLE_ROLES[n.tagName]);
            else n.removeAttribute('role');
        });
        quitarEncabezadoOculto(table, on);
    }

    // En tarjetas el CSS oculta los <th> sin controles: una fila con rol "row" cuyas celdas no se ven rompe el arbol de
    // accesibilidad (aria-required-children). Esa franja no aporta nada al lector (cada celda ya lleva su etiqueta), asi que se
    // presenta sin semantica de tabla mientras ningun <th> sea visible.
    function quitarEncabezadoOculto(table, on) {
        var thead = table.tHead;
        if (!on || !thead) return;
        var algunoVisible = Array.prototype.some.call(thead.querySelectorAll('th'), function (th) {
            return window.getComputedStyle(th).display !== 'none';
        });
        if (algunoVisible) return;
        thead.setAttribute('role', 'presentation');
        Array.prototype.forEach.call(thead.querySelectorAll('tr, th'), function (n) { n.setAttribute('role', 'presentation'); });
    }

    // El lugar de la tabla: su región con scroll horizontal o, si no tiene, su contenedor.
    function lugarDe(table) {
        return table.closest('[data-oc-scroll-region]') || table.parentElement;
    }

    // ¿Tarjetas? En teléfono, siempre. Si no, solo si como tabla no entra en un lugar angosto. Se mide como tabla
    // (sin el atributo) dentro del mismo cuadro, antes de pintar: no se ve el cambio.
    function tarjetas(table) {
        if (mq.matches) return true;
        var lugar = lugarDe(table);
        var ancho = lugar ? lugar.clientWidth : 0;
        if (!ancho || ancho >= ANGOSTO) return false;
        var antes = table.hasAttribute('data-erp-tarjetas');
        if (antes) table.removeAttribute('data-erp-tarjetas');
        var necesita = table.scrollWidth;
        if (antes) table.setAttribute('data-erp-tarjetas', '');
        return necesita > ancho + 1;
    }

    function modo(table) {
        var on = tarjetas(table);
        if (on !== table.hasAttribute('data-erp-tarjetas')) table.toggleAttribute('data-erp-tarjetas', on);
        setRoles(table, on);
    }

    function refresh(table) {
        annotate(table);
        modo(table);
    }

    // El tamaño del lugar cambia con la ventana, el zoom, el menú lateral o un panel que se abre al lado. La tabla misma se
    // ensancha después de iniciarse (los anchos y el orden de las columnas, la fuente que termina de cargar): también se mide.
    // Al decidir se mide como tabla y se vuelve al modo elegido, así que esa medición no cambia el tamaño final ni repite el aviso.
    var medir = typeof ResizeObserver === 'function' ? new ResizeObserver(function (entradas) {
        entradas.forEach(function (e) {
            if (e.target.tagName === 'TABLE') { if (e.target.isConnected) modo(e.target); return; }
            tables.forEach(function (t) { if (t.isConnected && lugarDe(t) === e.target) modo(t); });
        });
    }) : null;

    function init(table) {
        if (vistas.has(table)) { refresh(table); return; }
        vistas.add(table);
        var pending = false;
        refresh(table);
        tables.push(table);
        var lugar = lugarDe(table);
        if (medir && lugar) medir.observe(lugar);
        if (medir) medir.observe(table);
        new MutationObserver(function () {
            if (pending) return;
            pending = true;
            window.requestAnimationFrame(function () { pending = false; refresh(table); });
        }).observe(table, { childList: true, subtree: true });
    }

    function boot() {
        Array.prototype.forEach.call(document.querySelectorAll('table[data-erp-cards]'), init);
        var onChange = function () {
            tables = tables.filter(function (t) { return t.isConnected; });
            tables.forEach(modo);
        };
        if (mq.addEventListener) mq.addEventListener('change', onChange); else mq.addListener(onChange);
        // Las tablas que llegan después (búsqueda en vivo, paneles por AJAX) se toman solas.
        new MutationObserver(function (cambios) {
            cambios.forEach(function (c) {
                Array.prototype.forEach.call(c.addedNodes, function (n) {
                    if (n.nodeType !== 1) return;
                    if (n.matches('table[data-erp-cards]')) init(n);
                    else Array.prototype.forEach.call(n.querySelectorAll('table[data-erp-cards]'), init);
                });
            });
        }).observe(document.body, { childList: true, subtree: true });
    }

    // Para una pantalla que reemplaza la tabla entera al buscar.
    window.TheBury = window.TheBury || {};
    window.TheBury.iniciarTarjetas = function (raiz) {
        Array.prototype.forEach.call(raiz.querySelectorAll('table[data-erp-cards]'), init);
    };

    // El script va al final del <body>: las tablas de la página ya están y se marcan antes de pintarse
    // (en el teléfono no asoma la tabla un instante antes de las tarjetas).
    if (document.body) boot(); else document.addEventListener('DOMContentLoaded', boot);
})();
