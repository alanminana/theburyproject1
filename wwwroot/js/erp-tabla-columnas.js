/*
 * erp-tabla-columnas.js — columnas configurables de una tabla (solo cuando es tabla, no en tarjetas).
 *
 * El servidor arma encabezado (_TablaColumnaEncabezado), celdas y panel «Columnas» (_TablaColumnasPanel) con la misma lista
 * (ColumnaTabla): todo lleva data-col. Acá solo se reordenan las celdas existentes, se ocultan y se ajusta el ancho mínimo de
 * cada columna. La preferencia se guarda en este navegador, por usuario y pantalla. Las tarjetas de pantallas angostas no cambian.
 *
 * Contrato del panel ([data-erp-columnas]):
 *   data-columnas-pantalla   identifica la preferencia: erp:<pantalla>:columnas:v1:<usuario>
 *   data-columnas-usuario    id del usuario
 *   data-columnas-tabla      selector de la tabla
 *   data-columnas-evento     evento del documento que avisa que la tabla se reemplazó (opcional)
 *
 * Reglas:
 *   - Las columnas que no están en la lista (selección, acciones…) son fijas y van antes o después de las configurables.
 *   - Una columna protegida (data-protegida) se mueve y se ensancha, pero no se oculta.
 *   - Dentro de cada par pesos/dólares va primero la moneda elegida en «Ver en» (data-moneda-principal de la tabla).
 *   - La tabla lleva data-con-<clave> por cada columna a la vista (para no repetir ese dato en otra celda).
 *   - Mover y cambiar el ancho también se puede con el teclado desde el panel; arrastrar es solo para mouse y lápiz.
 *   - La columna principal (li[data-col-fija] del panel; Producto en Inventario) es fija y ocupa el espacio libre. Su ancho no es
 *     un mínimo: se puede angostar o ensanchar. El encabezado con un ancho elegido lleva data-col-ajustada, y la pantalla decide
 *     adónde va el espacio que deja.
 */
(function () {
    'use strict';

    document.querySelectorAll('[data-erp-columnas]').forEach(iniciar);

    function iniciar(panel) {
        var CLAVE = 'erp:' + panel.getAttribute('data-columnas-pantalla') + ':columnas:v1:' + (panel.getAttribute('data-columnas-usuario') || 'anonimo');
        var SELECTOR = panel.getAttribute('data-columnas-tabla');
        var EVENTO = panel.getAttribute('data-columnas-evento');
        var PASO = 16;
        var ANCHO_MIN = 48;
        var ANCHO_MAX = 512;
        // La principal parte de todo el espacio libre: pasos más largos y sin el tope de las demás.
        var PASO_PRINCIPAL = 48;
        var ANCHO_MAX_PRINCIPAL = 1600;
        var UMBRAL_ARRASTRE = 6;
        var MAX_CLAVES = 40;

        var lista = panel.querySelector('[data-columnas-lista]');
        var aviso = panel.querySelector('[data-columnas-estado]');
        var items = Array.prototype.slice.call(lista.querySelectorAll('li[data-col]'));
        var claves = items.map(function (li) { return li.getAttribute('data-col'); });
        var porClave = {};
        var titulos = {};
        var pares = {}; // clave en dólares -> clave en pesos
        var socio = {}; // cada integrante de un par -> el otro
        var protegidas = {};
        items.forEach(function (li) {
            var clave = li.getAttribute('data-col');
            porClave[clave] = li;
            titulos[clave] = li.getAttribute('data-titulo') || clave;
            if (li.getAttribute('data-par')) pares[clave] = li.getAttribute('data-par');
            if (li.hasAttribute('data-protegida')) protegidas[clave] = true;
        });
        Object.keys(pares).forEach(function (dolares) {
            if (!Object.prototype.hasOwnProperty.call(porClave, pares[dolares])) return;
            socio[dolares] = pares[dolares];
            socio[pares[dolares]] = dolares;
        });
        var itemPrincipal = lista.querySelector('li[data-col-fija]');
        var principal = itemPrincipal ? itemPrincipal.getAttribute('data-col-fija') : null;
        if (principal) titulos[principal] = itemPrincipal.getAttribute('data-titulo') || principal;
        var defecto = {
            orden: claves.slice(),
            ocultas: items.filter(function (li) { return li.getAttribute('data-defecto') === 'oculta'; })
                .map(function (li) { return li.getAttribute('data-col'); })
        };

        function conocida(clave) { return Object.prototype.hasOwnProperty.call(porClave, clave); }
        function conjunto(arreglo) { var c = {}; arreglo.forEach(function (k) { c[k] = true; }); return c; }
        function iguales(a, b) { return a.length === b.length && a.every(function (v, i) { return v === b[i]; }); }
        function acotar(px, clave) {
            return Math.round(Math.min(clave === principal ? ANCHO_MAX_PRINCIPAL : ANCHO_MAX, Math.max(ANCHO_MIN, px)));
        }
        function textoValido(v) { return typeof v === 'string' && v.length > 0 && v.length <= 40; }

        // ── Estado y almacenamiento ────────────────────────────────

        /**
         * Normaliza lo guardado: conserva las claves que hoy no existen (una columna en dólares sin cotización, el costo sin
         * permiso) para no perder su preferencia, y suma las columnas nuevas en su lugar y visibilidad por defecto.
         */
        function normalizar(guardado) {
            var g = guardado && typeof guardado === 'object' ? guardado : {};
            var orden = [];
            var vistos = {};
            (Array.isArray(g.orden) ? g.orden : []).forEach(function (k) {
                if (textoValido(k) && !vistos[k] && orden.length < MAX_CLAVES) { vistos[k] = true; orden.push(k); }
            });
            var nuevas = defecto.orden.filter(function (k) { return !vistos[k]; });
            nuevas.forEach(function (k) {
                var i = defecto.orden.indexOf(k);
                var previa = null;
                for (var j = i - 1; j >= 0 && previa === null; j--) {
                    if (orden.indexOf(defecto.orden[j]) >= 0) previa = defecto.orden[j];
                }
                orden.splice(previa === null ? 0 : orden.indexOf(previa) + 1, 0, k);
            });

            var ocultas = (Array.isArray(g.ocultas) ? g.ocultas : []).filter(function (k, i, a) {
                return textoValido(k) && !protegidas[k] && a.indexOf(k) === i && (vistos[k] || !conocida(k));
            });
            nuevas.forEach(function (k) { if (defecto.ocultas.indexOf(k) >= 0) ocultas.push(k); });

            var anchos = {};
            if (g.anchos && typeof g.anchos === 'object') {
                Object.keys(g.anchos).slice(0, MAX_CLAVES).forEach(function (k) {
                    var px = g.anchos[k];
                    if (textoValido(k) && typeof px === 'number' && isFinite(px)) anchos[k] = acotar(px, k);
                });
            }
            return { orden: orden, ocultas: ocultas, anchos: anchos };
        }

        function leer() {
            var guardado = null;
            try {
                var crudo = window.localStorage.getItem(CLAVE);
                if (crudo) guardado = JSON.parse(crudo);
            } catch (e) { guardado = null; }
            try { return normalizar(guardado); } catch (e) { return normalizar(null); }
        }

        function guardar() {
            try {
                window.localStorage.setItem(CLAVE, JSON.stringify({ v: 1, orden: estado.orden, ocultas: estado.ocultas, anchos: estado.anchos }));
            } catch (e) { /* sin almacenamiento: vale para esta página */ }
        }

        var estado = leer();

        // ── Orden efectivo ─────────────────────────────────────────

        function tabla() { return document.querySelector(SELECTOR); }

        function boton() { return document.querySelector('[data-columnas-abrir][popovertarget="' + panel.id + '"]'); }

        function monedaPrincipal() {
            var t = tabla();
            return t && t.getAttribute('data-moneda-principal') === 'USD' ? 'USD' : 'ARS';
        }

        /**
         * Orden de las columnas que existen hoy. Cada par pesos/dólares va junto, en el lugar del primero de los dos, encabezado
         * por la moneda elegida: un orden guardado que los separe (de otra versión o editado a mano) se muestra con el par unido.
         */
        function ordenEfectivo(orden) {
            var base = (orden || estado.orden).filter(conocida);
            var usd = monedaPrincipal() === 'USD';
            var efectivo = [];
            base.forEach(function (k) {
                if (efectivo.indexOf(k) >= 0) return;
                var otro = socio[k];
                if (!otro || base.indexOf(otro) < 0) { efectivo.push(k); return; }
                var dolares = pares[k] ? k : otro;
                var pesos = pares[k] ? otro : k;
                if (usd) efectivo.push(dolares, pesos);
                else efectivo.push(pesos, dolares);
            });
            return efectivo;
        }

        /** Agrupa el orden efectivo en bloques: un par es un bloque de dos; el resto, de uno. */
        function bloques(efectivo) {
            var res = [];
            for (var i = 0; i < efectivo.length; i++) {
                var otro = socio[efectivo[i]];
                if (otro && otro === efectivo[i + 1]) { res.push([efectivo[i], otro]); i++; }
                else res.push([efectivo[i]]);
            }
            return res;
        }

        function bloqueDe(lista, clave) {
            for (var i = 0; i < lista.length; i++) if (lista[i].indexOf(clave) >= 0) return i;
            return -1;
        }

        /** Escribe un orden efectivo nuevo sobre lo guardado (las claves que hoy no existen quedan en su lugar). */
        function conOrden(bs) {
            var efectivo = [].concat.apply([], bs);
            var n = 0;
            return estado.orden.map(function (k) { return conocida(k) ? efectivo[n++] : k; });
        }

        /** Orden resultante de mover una columna (con su par) un lugar (delta -1 o 1), o null si no cambia nada. */
        function ordenAlMover(clave, delta) {
            var antes = ordenEfectivo();
            var bs = bloques(antes);
            var i = bloqueDe(bs, clave);
            var j = i + delta;
            if (i < 0 || j < 0 || j >= bs.length) return null;
            var propio = bs[i];
            bs[i] = bs[j];
            bs[j] = propio;
            var orden = conOrden(bs);
            return iguales(ordenEfectivo(orden), antes) ? null : orden;
        }

        /** Orden resultante de llevar una columna (con su par) antes de otra (o al final si antesDe es ''), o null si no cambia nada. */
        function ordenAlLlevar(clave, antesDe) {
            var previo = ordenEfectivo();
            var bs = bloques(previo);
            var i = bloqueDe(bs, clave);
            if (i < 0) return null;
            var propio = bs.splice(i, 1)[0];
            if (antesDe) {
                var j = bloqueDe(bs, antesDe);
                if (j < 0) return null;
                bs.splice(j, 0, propio);
            } else {
                bs.push(propio);
            }
            var orden = conOrden(bs);
            return iguales(ordenEfectivo(orden), previo) ? null : orden;
        }

        // ── Aplicar a la tabla y al panel ──────────────────────────

        function moverNodo(padre, nodo, referencia) {
            if (typeof padre.moveBefore === 'function') {
                try { padre.moveBefore(nodo, referencia); return; } catch (e) { /* cae a insertBefore */ }
            }
            padre.insertBefore(nodo, referencia);
        }

        function ordenarFila(fila, orden) {
            var celdas = {};
            var actual = [];
            Array.prototype.forEach.call(fila.children, function (celda) {
                var k = celda.getAttribute('data-col');
                if (k && conocida(k)) { celdas[k] = celda; actual.push(k); }
            });
            var deseado = orden.filter(function (k) { return celdas[k]; });
            if (iguales(actual, deseado)) return;
            // La celda fija que sigue a las configurables (o el final de la fila).
            var referencia = celdas[actual[actual.length - 1]].nextElementSibling;
            deseado.forEach(function (k) { moverNodo(fila, celdas[k], referencia); });
        }

        function aplicar() {
            var orden = ordenEfectivo();
            var ocultas = conjunto(estado.ocultas);
            var t = tabla();
            if (t) {
                Array.prototype.forEach.call(t.rows, function (fila) { ordenarFila(fila, orden); });
                t.querySelectorAll('[data-col]').forEach(function (celda) {
                    var k = celda.getAttribute('data-col');
                    if (conocida(k)) celda.toggleAttribute('data-col-oculta', !!ocultas[k]);
                });
                t.querySelectorAll('thead th[data-col]').forEach(function (th) {
                    var px = estado.anchos[th.getAttribute('data-col')];
                    if (px) th.style.setProperty('--erp-col-ancho', px + 'px');
                    else th.style.removeProperty('--erp-col-ancho');
                    th.toggleAttribute('data-col-ajustada', !!px);
                });
                claves.forEach(function (k) { t.toggleAttribute('data-con-' + k, !ocultas[k]); });
                t.setAttribute('data-columnas', '');
            }
            var abrir = boton();
            if (abrir) abrir.hidden = false;
            pintarPanel(orden, ocultas);
        }

        function pintarPanel(orden, ocultas) {
            var activo = document.activeElement;
            orden.forEach(function (k) { moverNodo(lista, porClave[k], null); });
            if (activo && panel.contains(activo) && document.activeElement !== activo) activo.focus({ preventScroll: true });

            items.forEach(function (li) {
                var k = li.getAttribute('data-col');
                var visible = !ocultas[k];
                li.querySelector('[data-columna-ver]').checked = visible;
                li.classList.toggle('erp-columnas__item--oculta', !visible);
                li.querySelector('[data-columna-mover="-1"]').disabled = ordenAlMover(k, -1) === null;
                li.querySelector('[data-columna-mover="1"]').disabled = ordenAlMover(k, 1) === null;
                li.querySelectorAll('[data-columna-ancho]').forEach(function (b) { b.disabled = !visible; });
            });
        }

        var temporizadorAviso = 0;
        function anunciar(texto) {
            window.clearTimeout(temporizadorAviso);
            aviso.textContent = '';
            // Breve espera: si el foco se movió con la fila, el anuncio del foco no tapa este.
            temporizadorAviso = window.setTimeout(function () { aviso.textContent = texto; }, 150);
        }

        function thDe(clave) {
            var t = tabla();
            return t ? t.querySelector('thead th[data-col="' + clave + '"]') : null;
        }

        function anchoDe(th) { return Math.round(th.getBoundingClientRect().width); }

        /** Ancho que la columna toma sola, sin preferencia (depende del contenido de la página a la vista). */
        function anchoNatural(th) {
            var previo = th.style.getPropertyValue('--erp-col-ancho');
            th.style.removeProperty('--erp-col-ancho');
            var natural = anchoDe(th);
            if (previo) th.style.setProperty('--erp-col-ancho', previo);
            return natural;
        }

        /**
         * Guarda un ancho solo si agranda la columna: a su ancho natural o menos, la preferencia sobra. La principal guarda
         * cualquier ancho, y si su pantalla no la deja tan angosta, el que de verdad tomó (así «Agrandar» actúa al primer paso).
         */
        function fijarAncho(clave, th, px) {
            if (clave === principal) estado.anchos[clave] = acotar(px, clave);
            else if (px > anchoNatural(th)) estado.anchos[clave] = acotar(px, clave);
            else delete estado.anchos[clave];
            aplicar();
            if (clave === principal) {
                var real = acotar(anchoDe(th), clave);
                if (real > estado.anchos[clave]) { estado.anchos[clave] = real; aplicar(); }
            }
            guardar();
        }

        // ── Acciones del panel ─────────────────────────────────────

        function cambiarVisibilidad(clave, visible) {
            estado.ocultas = estado.ocultas.filter(function (k) { return k !== clave; });
            if (!visible) estado.ocultas.push(clave);
            guardar();
            aplicar();
            anunciar(titulos[clave] + (visible ? ': visible.' : ': oculta.'));
        }

        function mover(clave, delta, boton) {
            var orden = ordenAlMover(clave, delta);
            if (!orden) return;
            estado.orden = orden;
            guardar();
            aplicar();
            var posicion = ordenEfectivo().indexOf(clave) + 1;
            anunciar(titulos[clave] + ': posición ' + posicion + ' de ' + claves.length + '.');
            // Si el botón quedó deshabilitado (primera o última posición), el foco pasa al otro botón de mover de la misma fila.
            if (boton.disabled) {
                var otro = porClave[clave].querySelector('[data-columna-mover="' + (-delta) + '"]');
                if (otro && !otro.disabled) otro.focus({ preventScroll: true });
            }
        }

        function cambiarAncho(clave, delta) {
            var th = thDe(clave);
            if (!th) return;
            var antes = anchoDe(th);
            fijarAncho(clave, th, antes + delta * (clave === principal ? PASO_PRINCIPAL : PASO));
            var ahora = anchoDe(th);
            // El ancho elegido funciona como mínimo: el contenido nunca se recorta.
            anunciar(delta < 0 && ahora >= antes
                ? titulos[clave] + ' ya está en su ancho mínimo.'
                : delta > 0 && ahora <= antes
                    ? titulos[clave] + ' ya está en su ancho máximo.'
                    : titulos[clave] + ': ' + ahora + ' píxeles de ancho.');
        }

        function restablecer() {
            try { window.localStorage.removeItem(CLAVE); } catch (e) { /* nada que borrar */ }
            estado = normalizar(null);
            aplicar();
            anunciar('Columnas restablecidas.');
        }

        panel.addEventListener('change', function (e) {
            var casilla = e.target.closest('[data-columna-ver]');
            if (!casilla) return;
            cambiarVisibilidad(casilla.closest('li[data-col]').getAttribute('data-col'), casilla.checked);
        });

        panel.addEventListener('click', function (e) {
            var boton = e.target.closest('button');
            if (!boton || boton.disabled) return;
            if (boton.hasAttribute('data-columnas-restablecer')) { restablecer(); return; }
            var li = boton.closest('li[data-col], li[data-col-fija]');
            if (!li) return;
            var clave = li.getAttribute('data-col') || li.getAttribute('data-col-fija');
            if (boton.hasAttribute('data-columna-mover')) mover(clave, Number(boton.getAttribute('data-columna-mover')), boton);
            else if (boton.hasAttribute('data-columna-ancho')) cambiarAncho(clave, Number(boton.getAttribute('data-columna-ancho')));
        });

        // ── Arrastre con puntero (mouse y lápiz) ───────────────────

        /** Cancela el arrastre en curso, si hay uno (p. ej. cuando una búsqueda reemplaza la tabla que se arrastraba). */
        var cancelarSeguimiento = null;

        function seguir(elemento, idPuntero, alMover, alSoltar, alCancelar) {
            function propio(ev) { return ev.pointerId === idPuntero; }
            function mov(ev) { if (propio(ev)) alMover(ev); }
            function fin(ev) { if (propio(ev)) { limpiar(); alSoltar(ev); } }
            function cancelar(ev) { if (!ev || propio(ev)) { limpiar(); alCancelar(); } }
            function tecla(ev) { if (ev.key === 'Escape') { ev.preventDefault(); limpiar(); alCancelar(); } }
            function limpiar() {
                elemento.removeEventListener('pointermove', mov);
                elemento.removeEventListener('pointerup', fin);
                elemento.removeEventListener('pointercancel', cancelar);
                elemento.removeEventListener('lostpointercapture', cancelar);
                document.removeEventListener('keydown', tecla, true);
                if (cancelarSeguimiento === cancelar) cancelarSeguimiento = null;
            }
            if (cancelarSeguimiento) cancelarSeguimiento();
            cancelarSeguimiento = cancelar;
            elemento.setPointerCapture(idPuntero);
            elemento.addEventListener('pointermove', mov);
            elemento.addEventListener('pointerup', fin);
            elemento.addEventListener('pointercancel', cancelar);
            elemento.addEventListener('lostpointercapture', cancelar);
            document.addEventListener('keydown', tecla, true);
        }

        function empezarAncho(e, borde) {
            var th = borde.closest('th');
            var t = th.closest('table');
            var clave = th.getAttribute('data-col');
            var x0 = e.clientX;
            var ancho0 = anchoDe(th);
            t.classList.add('erp-tabla--ajustando');
            th.classList.add('erp-col--ajustando');
            function terminar() {
                t.classList.remove('erp-tabla--ajustando');
                th.classList.remove('erp-col--ajustando');
            }
            seguir(borde, e.pointerId, function (ev) {
                // Mientras se arrastra ya cuenta como elegido: la principal se angosta en vivo (Escape lo deshace con aplicar).
                th.setAttribute('data-col-ajustada', '');
                th.style.setProperty('--erp-col-ancho', acotar(ancho0 + ev.clientX - x0, clave) + 'px');
            }, function () {
                terminar();
                fijarAncho(clave, th, anchoDe(th));
                anunciar(titulos[clave] + ': ' + anchoDe(th) + ' píxeles de ancho.');
            }, function () {
                terminar();
                aplicar();
            });
        }

        function empezarMover(e, asa) {
            var th = asa.closest('th');
            var fila = th.parentElement;
            var t = th.closest('table');
            var envoltorio = t.parentElement;
            var clave = th.getAttribute('data-col');
            var compania = socio[clave] ? fila.querySelector(':scope > th[data-col="' + socio[clave] + '"]') : null;
            var x0 = e.clientX;
            var arrastrando = false;
            var destino; // clave antes de la cual queda, '' = al final, undefined = sin cambio

            function candidatos() {
                return Array.prototype.filter.call(fila.children, function (celda) {
                    return conocida(celda.getAttribute('data-col')) && !celda.hasAttribute('data-col-oculta');
                });
            }

            function marcar(x) {
                if (x === null) { envoltorio.removeAttribute('data-destino'); return; }
                var rTabla = t.getBoundingClientRect();
                var rEnv = envoltorio.getBoundingClientRect();
                var arriba = Math.max(rTabla.top, rEnv.top, 0);
                var abajo = Math.min(rTabla.bottom, rEnv.bottom, window.innerHeight);
                envoltorio.style.setProperty('--erp-destino-x', Math.round(x) + 'px');
                envoltorio.style.setProperty('--erp-destino-y', Math.round(arriba) + 'px');
                envoltorio.style.setProperty('--erp-destino-h', Math.max(0, Math.round(abajo - arriba)) + 'px');
                envoltorio.setAttribute('data-destino', '');
            }

            function terminar() {
                t.classList.remove('erp-tabla--moviendo');
                th.classList.remove('erp-col--arrastrada');
                if (compania) compania.classList.remove('erp-col--arrastrada');
                marcar(null);
            }

            seguir(asa, e.pointerId, function (ev) {
                if (!arrastrando) {
                    if (Math.abs(ev.clientX - x0) < UMBRAL_ARRASTRE) return;
                    arrastrando = true;
                    t.classList.add('erp-tabla--moviendo');
                    th.classList.add('erp-col--arrastrada');
                    if (compania) compania.classList.add('erp-col--arrastrada');
                }
                var celdas = candidatos();
                var rFila = fila.getBoundingClientRect();
                var x = Math.min(Math.max(ev.clientX, rFila.left), rFila.right);
                var siguiente = null;
                for (var i = 0; i < celdas.length && siguiente === null; i++) {
                    var r = celdas[i].getBoundingClientRect();
                    if (r.left + r.width / 2 > x) siguiente = celdas[i];
                }
                // Entre los dos importes de un par no hay lugar: el destino pasa a ser el comienzo del par.
                var previa = siguiente ? celdas[celdas.indexOf(siguiente) - 1] : null;
                if (previa && previa !== th && socio[siguiente.getAttribute('data-col')] === previa.getAttribute('data-col')) siguiente = previa;
                var propio = celdas.indexOf(th);
                var sinCambio = siguiente === th || siguiente === celdas[propio + 1] || (siguiente === null && propio === celdas.length - 1);
                destino = sinCambio ? undefined : (siguiente ? siguiente.getAttribute('data-col') : '');
                if (destino !== undefined && !ordenAlLlevar(clave, destino)) destino = undefined;
                marcar(destino === undefined ? null
                    : siguiente ? siguiente.getBoundingClientRect().left
                        : celdas[celdas.length - 1].getBoundingClientRect().right);
            }, function () {
                terminar();
                if (!arrastrando || destino === undefined) return;
                var orden = ordenAlLlevar(clave, destino);
                if (!orden) return;
                estado.orden = orden;
                guardar();
                aplicar();
                anunciar(titulos[clave] + ': posición ' + (ordenEfectivo().indexOf(clave) + 1) + ' de ' + claves.length + '.');
            }, function () {
                terminar();
                if (arrastrando) anunciar('Movimiento cancelado.');
            });
        }

        document.addEventListener('pointerdown', function (e) {
            if (e.button !== 0 || e.pointerType === 'touch') return;
            var borde = e.target.closest('[data-col-borde]');
            var asa = borde ? null : e.target.closest('[data-col-asa]');
            if ((!borde && !asa) || !tabla() || !tabla().contains(e.target)) return;
            e.preventDefault();
            if (borde) empezarAncho(e, borde);
            else empezarMover(e, asa);
        });

        // Doble clic en el borde: la columna vuelve a su ancho automático.
        document.addEventListener('dblclick', function (e) {
            var borde = e.target.closest('[data-col-borde]');
            if (!borde || !tabla() || !tabla().contains(borde)) return;
            var clave = borde.closest('th').getAttribute('data-col');
            delete estado.anchos[clave];
            guardar();
            aplicar();
            anunciar(titulos[clave] + ': ancho automático.');
        });

        if (EVENTO) {
            document.addEventListener(EVENTO, function () {
                if (cancelarSeguimiento) cancelarSeguimiento();
                aplicar();
            });
        }
        aplicar();
    }
})();
