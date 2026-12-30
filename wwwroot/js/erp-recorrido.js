/* Recorridos guiados (CatalogoAyuda → <script type="application/json" id="erp-recorridos"> en _AyudaGeneral) sobre Driver.js
   (wwwroot/lib/driver.js). Hay dos clases:
   - De pantalla («Recorrer esta pantalla»): resalta y explica cada parte, no deja accionar lo resaltado y salta lo que no se ve.
   - De tarea («Mostrame cómo hacerlo»): acompaña al usuario mientras hace la tarea en la pantalla real. En un paso «tocar» avanza cuando
     el usuario toca lo señalado (abrir una ventana, una pestaña, un enlace); en uno «completar» el usuario escribe o elige y sigue con
     «Siguiente». Espera lo que aparece después, como una ventana que llega del servidor; si un paso obligatorio no aparece, avisa y
     termina. Si el recorrido pasa a otra página, guarda el paso en sessionStorage (10 minutos) y sigue al cargar esa página.
     Si lo que hay que tocar está en varias filas de una lista, resalta la lista y deja elegir cualquiera de esas filas; si después falta
     algo, el aviso dice que puede ser lo elegido y que se pruebe con otra.
   Ninguno completa campos ni envía formularios: el envío queda bloqueado mientras dura. Esc termina solo el recorrido: los <dialog> no se
   cierran y las ventanas propias de cada módulo miran html[data-erp-recorrido] para no cerrarse.
   Se inicia con el evento erp-recorrido:iniciar (botones data-erp-recorrido-iniciar, en erp-ayuda.js) o con ?recorrido=<clave>. */
(function () {
    'use strict';

    var datos = document.getElementById('erp-recorridos');
    // Recorrido pedido desde la ayuda que empieza en otra pantalla: esa pantalla mandó al usuario acá (Nueva venta sin caja abierta).
    var datosPedido = document.getElementById('erp-recorrido-pedido');
    var libreria = window.driver && window.driver.js && window.driver.js.driver;
    if ((!datos && !datosPedido) || typeof libreria !== 'function') return;

    var recorridos = [];
    var pedidoDeOtraPantalla = null;
    try {
        if (datos) recorridos = JSON.parse(datos.textContent);
        if (datosPedido) pedidoDeOtraPantalla = JSON.parse(datosPedido.textContent);
    } catch (e) {
        return;
    }
    if (!Array.isArray(recorridos) || (recorridos.length === 0 && !pedidoDeOtraPantalla)) return;

    var GUARDADO = 'erp-recorrido';
    var VIGENCIA_MS = 10 * 60 * 1000;
    var ESPERA_MS = 6000;
    var raiz = document.documentElement;
    var reducido = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var activo = null;
    var MARCA_OPCION = 'data-erp-recorrido-opcion';
    // Paso «tocar» que deja elegir entre varias filas: { contenedor, opciones, espacio }. Solo uno a la vez, el del paso que se muestra.
    var eleccion = null;

    function escapar(texto) {
        return window.TheBury && typeof window.TheBury.escapeHtml === 'function'
            ? window.TheBury.escapeHtml(texto)
            : String(texto).replace(/[&<>"']/g, function (c) {
                return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
            });
    }

    // Dentro de un <details> cerrado (fuera de su <summary>): no se pinta, pero conserva sus cajas, así que getClientRects() lo daba por
    // visible y el recorrido señalaba un formulario plegado. El <details> cerrado y su <summary> sí se ven.
    function plegado(el) {
        for (var d = el.parentElement && el.parentElement.closest('details:not([open])'); d; d = d.parentElement && d.parentElement.closest('details:not([open])')) {
            var resumen = d.querySelector(':scope > summary');
            if (!resumen || !resumen.contains(el)) return true;
        }
        return false;
    }

    function visible(el) {
        if (!el || el.closest('[hidden], [inert]') || plegado(el)) return false;
        var estilo = getComputedStyle(el);
        return el.getClientRects().length > 0 && estilo.visibility !== 'hidden';
    }

    function buscar(ancla) {
        try {
            return document.querySelector(ancla);
        } catch (e) {
            return null;
        }
    }

    // La primera coincidencia que se ve: en una lista filtrada, las filas ocultas pueden quedar antes que las visibles.
    function buscarVisible(ancla) {
        var todos;
        try {
            todos = document.querySelectorAll(ancla);
        } catch (e) {
            return null;
        }
        for (var i = 0; i < todos.length; i++) {
            if (visible(todos[i])) return todos[i];
        }
        return null;
    }

    function buscarTodasVisibles(ancla) {
        var todos;
        try {
            todos = document.querySelectorAll(ancla);
        } catch (e) {
            return [];
        }
        return Array.prototype.filter.call(todos, visible);
    }

    var FILA = 'tr, li, article, [role="row"]';

    function ancestroComun(elementos) {
        var c = elementos[0].parentElement;
        while (c && !elementos.every(function (e) { return c.contains(e); })) c = c.parentElement;
        return c;
    }

    function distintos(lista) {
        return lista.every(function (x, i) { return x && lista.indexOf(x) === i; });
    }

    /**
     * Lo que hay que tocar está en varias filas de una lista (Ver, Editar, Más acciones…): el bloque que las contiene a todas, para resaltarlo y
     * dejar elegir la fila. Cada una tiene que estar en su propia fila: un tr, li, article o role="row", o, en una lista de tarjetas, su propio
     * hijo del bloque común, todos de la misma etiqueta y la misma primera clase (div.doc-op-item, a.card). El bloque no puede ser la página
     * entera ni una barra de navegación (pestañas, menú): elegir ahí no es elegir un registro. Si no, se señala la primera, como siempre: dos
     * copias sueltas de un botón (arriba y abajo) no son una lista.
     */
    function contenedorDeFilas(opciones) {
        if (opciones.length < 2) return null;
        var filas = opciones.map(function (o) { return o.closest(FILA); });
        var c;
        if (distintos(filas)) {
            c = ancestroComun(filas);
        } else {
            c = ancestroComun(opciones);
            if (!c || opciones.indexOf(c) >= 0) return null;
            var items = opciones.map(function (o) {
                var e = o;
                while (e && e.parentElement !== c) e = e.parentElement;
                return e;
            });
            var clase = function (e) { return (e.className && typeof e.className === 'string' ? e.className.trim().split(/\s+/)[0] : '') || ''; };
            if (!distintos(items) || !clase(items[0])
                || !items.every(function (e) { return e.tagName === items[0].tagName && clase(e) === clase(items[0]); })) return null;
        }
        if (!c || c === document.body || c === raiz || c.matches('main, [role="main"]')
            || c.closest('nav, [role="tablist"], [role="menubar"], [role="toolbar"]')) return null;
        return c;
    }

    // Lo que se desplaza alrededor de la lista: el primer ancestro con desplazamiento propio que de verdad se mueve, o la página.
    function desplazable(el) {
        for (var e = el.parentElement; e && e !== document.body; e = e.parentElement) {
            var y = getComputedStyle(e).overflowY;
            if ((y === 'auto' || y === 'scroll') && e.scrollHeight > e.clientHeight) return e;
        }
        return document.scrollingElement || raiz;
    }

    /**
     * Con la lista resaltada más alta que la pantalla, el globo queda sobre las últimas filas (a 390, abajo). Mientras se elige, el área que se
     * desplaza suma lugar al final, para que la última suba por encima del globo, y scroll-padding, para que el foco con Tab no quede debajo
     * (WCAG 2.4.11). Estilos por CSSOM, que la CSP admite; al terminar vuelven los que había.
     */
    var ESPACIO_GLOBO = '18rem';
    function reservarEspacio(contenedor) {
        var d = desplazable(contenedor);
        var previo = { el: d, padding: d.style.paddingBottom, scroll: d.style.scrollPaddingBottom };
        var actual = parseFloat(getComputedStyle(d).paddingBottom) || 0;
        d.style.paddingBottom = 'calc(' + actual + 'px + ' + ESPACIO_GLOBO + ')';
        d.style.scrollPaddingBottom = ESPACIO_GLOBO;
        return previo;
    }

    function limpiarEleccion() {
        if (!eleccion) return;
        eleccion.opciones.forEach(function (o) { o.removeAttribute(MARCA_OPCION); });
        var e = eleccion.espacio;
        e.el.style.paddingBottom = e.padding;
        e.el.style.scrollPaddingBottom = e.scroll;
        eleccion = null;
    }

    /** El elemento de un paso «tocar»: la lista, si deja elegir entre varias filas; si no, la primera coincidencia que se ve. */
    function elementoParaTocar(ancla) {
        var opciones = buscarTodasVisibles(ancla);
        var contenedor = contenedorDeFilas(opciones);
        // Driver.js vuelve a pedir el elemento mientras el paso está a la vista: si nada cambió, las marcas quedan como están.
        if (eleccion && eleccion.contenedor === contenedor && eleccion.opciones.length === opciones.length
            && eleccion.opciones.every(function (o, i) { return o === opciones[i]; })) return contenedor;
        limpiarEleccion();
        if (!contenedor) return opciones[0] || null;
        opciones.forEach(function (o) { o.setAttribute(MARCA_OPCION, ''); });
        eleccion = { contenedor: contenedor, opciones: opciones, espacio: reservarEspacio(contenedor) };
        return contenedor;
    }

    function esOpcion(objetivo) {
        return !!(eleccion && objetivo && eleccion.opciones.some(function (o) { return o.contains(objetivo); }));
    }

    // Mientras se elige una fila, la lista resaltada solo acepta tocar una de las filas marcadas: los demás botones de la lista (Eliminar,
    // otra acción) no reaccionan, como el resto de la pantalla debajo del velo.
    document.addEventListener('click', function (e) {
        if (!eleccion || !eleccion.contenedor.contains(e.target) || esOpcion(e.target)) return;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    function bloquearEnvio(e) {
        e.preventDefault();
        e.stopImmediatePropagation();
    }

    // Esc durante un recorrido: lo cierra Driver.js; acá se evita que también se cierre el <dialog> abierto (con lo que el usuario escribió).
    // Además de cancelarlo, el evento no sigue: así tampoco lo atienden los «cancel» de cada ventana, que la cierran ellos mismos
    // (por ejemplo, los paneles de Inventario preguntan «¿Descartar los cambios?»).
    document.addEventListener('cancel', function (e) {
        if (!raiz.hasAttribute('data-erp-recorrido')) return;
        e.preventDefault();
        e.stopPropagation();
    }, true);

    function leerGuardado() {
        var guardado = null;
        try {
            guardado = JSON.parse(sessionStorage.getItem(GUARDADO) || 'null');
            sessionStorage.removeItem(GUARDADO);
        } catch (e) {
            return null;
        }
        return guardado && Date.now() - guardado.cuando < VIGENCIA_MS ? guardado : null;
    }

    /** eligio: el paso anterior dejó elegir una fila; si en la página siguiente falta algo, el aviso lo dice. */
    function guardar(clave, paso, eligio) {
        try {
            sessionStorage.setItem(GUARDADO, JSON.stringify({ clave: clave, paso: paso, eligio: !!eligio, cuando: Date.now() }));
        } catch (e) { /* sin almacenamiento el recorrido no sigue en la otra página */ }
    }

    /** Opciones comunes. origen: el control enfocado al empezar, para devolverle el foco al terminar. */
    function opciones(origen, extra) {
        var base = {
            popoverClass: 'erp-recorrido',
            showProgress: true,
            progressText: '{{current}} de {{total}}',
            nextBtnText: 'Siguiente',
            prevBtnText: 'Anterior',
            doneBtnText: 'Terminar',
            closeBtnLabel: 'Cerrar el recorrido',
            disableActiveInteraction: true,
            allowKeyboardControl: true,
            overlayClickBehavior: 'none',
            focus: 'popover',
            animate: !reducido,
            // Desplazamiento inmediato: con el suave, una flecha pulsada mientras la pantalla se mueve se perdía (Driver.js la descarta).
            smoothScroll: false,
            stagePadding: 6,
            stageRadius: 10,
            onPopoverRender: function (popover) {
                // El globo ya es role=dialog con el título como nombre; se suma el texto como descripción y el ícono de cerrar del ERP.
                popover.description.id = 'driver-popover-description';
                popover.wrapper.setAttribute('aria-describedby', 'driver-popover-description');
                popover.closeButton.innerHTML = '<span class="material-symbols-outlined" aria-hidden="true">close</span>';
                popover.closeButton.setAttribute('aria-label', 'Cerrar el recorrido');
                // Paso que deja elegir una fila: se dice debajo de la instrucción. El globo se reusa entre pasos: la nota se saca y se vuelve a
                // poner solo si este paso deja elegir.
                var previa = popover.wrapper.querySelector('.erp-recorrido__eleccion');
                if (previa) previa.remove();
                var instruccion = eleccion && popover.wrapper.querySelector('.driver-popover-instruction');
                if (instruccion) {
                    var nota = document.createElement('p');
                    nota.className = 'erp-recorrido__eleccion';
                    nota.textContent = 'Si hay varias, elegí la que necesitás: las que se pueden tocar tienen un borde punteado.';
                    instruccion.insertAdjacentElement('afterend', nota);
                }
            },
            onDestroyed: function () {
                limpiarEleccion();
                document.removeEventListener('submit', bloquearEnvio, true);
                raiz.removeAttribute('data-erp-recorrido');
                activo = null;
                if (extra && typeof extra.alTerminar === 'function' && extra.alTerminar() === false) return;
                // Si el recorrido arrancó sin un control enfocado (por ?recorrido=) o el control ya no se ve, el foco vuelve al botón de ayuda.
                var destino = origen && origen !== document.body && document.contains(origen) && visible(origen) ? origen : document.getElementById('btn-ayuda');
                if (destino && typeof destino.focus === 'function') destino.focus();
            }
        };
        if (extra && extra.driver) Object.keys(extra.driver).forEach(function (k) { base[k] = extra.driver[k]; });
        return base;
    }

    function arrancar(config, indice) {
        document.addEventListener('submit', bloquearEnvio, true);
        raiz.setAttribute('data-erp-recorrido', '');
        activo = libreria(config);
        activo.drive(indice || 0);
    }

    // ── Recorrido de pantalla ──
    function iniciarPantalla(recorrido, origen) {
        var pasos = [{
            popover: { title: escapar(recorrido.titulo), description: escapar(recorrido.introduccion) }
        }];
        recorrido.pasos.forEach(function (paso) {
            var elemento = buscar(paso.ancla);
            if (!visible(elemento)) return;
            pasos.push({
                element: elemento,
                popover: { title: escapar(paso.titulo), description: escapar(paso.texto) }
            });
        });
        var config = opciones(origen);
        config.steps = pasos;
        arrancar(config);
    }

    // ── Recorrido de tarea ──

    /**
     * Globo final cuando falta un elemento: dice qué no se encontró y ofrece la guía escrita. Si el recorrido trabaja sobre algo ya cargado
     * (requisito), lo nombra primero y ofrece el recorrido que lo crea: en una pantalla sin datos es la causa más probable.
     */
    function avisarFaltante(recorrido, paso, origen, eligio) {
        var texto = 'No encuentro «' + escapar(paso.titulo) + '» en esta pantalla. ';
        if (eligio) {
            // Con datos, lo más probable: lo elegido en la lista no está en el estado que hace falta.
            texto += recorrido.requisito ? 'Para esto tiene que haber ' + escapar(recorrido.requisito.que) + '. ' : '';
            texto += 'Puede que lo que elegiste en la lista no esté en ese estado: volvé atrás y probá con otro de la lista. El recorrido termina acá.';
        } else if (recorrido.requisito) {
            texto += 'Para esto tiene que haber ' + escapar(recorrido.requisito.que) + '. Si todavía no hay, empezá por ahí. Si ya hay, puede '
                + 'que tu usuario no tenga permiso para esto o que la pantalla esté en otro estado. El recorrido termina acá.';
        } else {
            texto += 'Puede que tu usuario no tenga permiso para esto, que la pantalla esté en otro estado o que haya cambiado. El recorrido '
                + 'termina acá.';
        }
        globoFinal(recorrido, texto, origen);
    }

    /** El recorrido pedido empieza en otra pantalla, que mandó al usuario acá con su aviso (Nueva venta sin una caja abierta). */
    function avisarOtraPantalla(recorrido) {
        var texto = 'Este recorrido empieza en otra pantalla, pero el sistema te trajo acá: mirá el aviso de esta pantalla.';
        if (recorrido.requisito) texto += ' Para esto tiene que haber ' + escapar(recorrido.requisito.que) + '.';
        globoFinal(recorrido, texto, null);
    }

    /**
     * Globo de cierre con su texto y, cada uno en su renglón, el recorrido que crea lo que falta (si hay y el usuario puede) y la guía
     * escrita: dos enlaces seguidos en el mismo renglón se leían como uno.
     */
    function globoFinal(recorrido, texto, origen) {
        var requisito = recorrido.requisito;
        if (requisito && requisito.recorrido) {
            texto += '<br><a href="' + escapar(requisito.recorrido.url) + '">Mostrame cómo: ' + escapar(requisito.recorrido.titulo) + '</a>';
        }
        if (recorrido.guia) texto += '<br><a href="' + escapar(recorrido.guia) + '">Leer la guía escrita</a>';
        var config = opciones(origen);
        config.showProgress = false;
        config.steps = [{ popover: { title: escapar(recorrido.titulo), description: texto, showButtons: ['next', 'close'], doneBtnText: 'Entendido' } }];
        arrancar(config);
    }

    /**
     * Arma los pasos de Driver.js de esta página, desde el paso global «desde» mientras sigan en esta pantalla. El elemento de cada paso se
     * busca al llegar a él (puede aparecer después de tocar algo, como una ventana que llega del servidor).
     */
    function iniciarTarea(recorrido, desde, origen, eligioAntes) {
        var total = recorrido.pasos.length;
        // «N de M» cuenta solo los pasos obligatorios: uno opcional que no está no deja un salto en la cuenta, y el que está se muestra sin número.
        var contados = recorrido.pasos.filter(function (p) { return !p.opcional; }).length;
        var numero = function (indice) {
            var n = 0;
            for (var k = 0; k <= indice; k++) if (!recorrido.pasos[k].opcional) n++;
            return n;
        };
        var pasos = [];
        var navegando = false;
        var faltante = null;
        // Se eligió una fila en un paso anterior (en la página anterior o en esta).
        var eligio = !!eligioAntes;

        if (desde === 0) {
            pasos.push({
                popover: {
                    title: escapar(recorrido.titulo),
                    description: escapar(recorrido.introduccion),
                    showProgress: false,
                    nextBtnText: 'Empezar'
                }
            });
        }

        for (var i = desde; i < total && recorrido.pasos[i].aqui; i++) {
            (function (paso, indice) {
                // Sigue en otra página: la del paso siguiente es otra pantalla, o lo señalado es un enlace a otra pestaña de esta.
                var otraPagina = indice + 1 < total && (!recorrido.pasos[indice + 1].aqui || !!paso.navega);
                var popover = {
                    title: escapar(paso.titulo),
                    progressText: numero(indice) + ' de ' + contados
                };
                if (paso.opcional) popover.showProgress = false;
                var step = {
                    // Se resuelve al mostrar el paso, así toma la fila que quedó a la vista después de buscar.
                    element: function () {
                        if (paso.accion === 'tocar') return elementoParaTocar(paso.ancla);
                        limpiarEleccion();
                        return buscarVisible(paso.ancla);
                    },
                    ancla: paso.ancla,
                    popover: popover,
                    waitForElement: paso.opcional ? 0 : ESPERA_MS,
                    skipMissingElement: !!paso.opcional
                };
                // El primer paso que se muestra en esta página no vuelve a la anterior (eso lo hace el navegador).
                if (pasos.length === 0) popover.showButtons = ['next', 'close'];

                if (paso.accion === 'tocar') {
                    // Paso de acción: el globo muestra la instrucción y avanza cuando el usuario toca lo señalado. Sin «Siguiente»: un
                    // botón apagado que se ve igual que uno activo confunde.
                    popover.instruction = escapar(paso.texto);
                    popover.showButtons = pasos.length === 0 ? ['close'] : ['previous', 'close'];
                    // En una lista que deja elegir, avanza solo con una fila marcada (los demás toques ya no llegan).
                    step.advanceOn = {
                        event: 'click',
                        when: function (elemento, s, extra) {
                            if (!eleccion || eleccion.contenedor !== elemento) return true;
                            var ok = esOpcion(extra && extra.event && extra.event.target);
                            if (ok) eligio = true;
                            return ok;
                        }
                    };
                    step.disableActiveInteraction = false;
                } else {
                    popover.description = escapar(paso.texto);
                    if (paso.accion === 'completar') step.disableActiveInteraction = false;
                }

                if (otraPagina) {
                    // Al tocar el enlace, el navegador cambia de página: se guarda el paso siguiente y el recorrido sigue allá.
                    popover.onNextClick = function () {
                        navegando = true;
                        guardar(recorrido.clave, indice + 1, eligio);
                        if (activo) activo.destroy();
                    };
                }
                pasos.push(step);
            })(recorrido.pasos[i], i);
        }
        if (pasos.length === 0) return;

        var config = opciones(origen, {
            driver: {
                // Un elemento que desaparece no se espera lo mismo que uno que tiene que aparecer: se vuelve atrás enseguida.
                waitForRemovedElement: 600,
                // Un elemento que no aparece a tiempo (permiso, estado de la pantalla): aviso y fin. El que desaparece porque el usuario cerró
                // la ventana en la que estaba vuelve al último paso de acción que sigue en pantalla (por ejemplo, «Tocá «Nuevo usuario»»).
                onElementMissing: function (elemento, step, extra) {
                    var driverActual = activo;
                    if (!driverActual) return false;
                    if (extra && extra.cause === 'timeout') {
                        faltante = step;
                        setTimeout(function () { driverActual.destroy(); }, 0);
                        return false;
                    }
                    var actual = driverActual.getActiveIndex() || 0;
                    for (var j = actual - 1; j >= 0; j--) {
                        if (pasos[j].advanceOn && buscarVisible(pasos[j].ancla)) {
                            setTimeout(function (destino) { return function () { driverActual.moveTo(destino); }; }(j), 0);
                            return false;
                        }
                    }
                    setTimeout(function () { driverActual.destroy(); }, 0);
                    return false;
                }
            },
            alTerminar: function () {
                if (navegando) return false;
                if (faltante) {
                    var paso = recorrido.pasos.filter(function (p) { return p.ancla === faltante.ancla; })[0];
                    if (paso) avisarFaltante(recorrido, paso, origen, eligio);
                    return false;
                }
                return true;
            }
        });
        config.steps = pasos;
        arrancar(config);
    }

    /** El enlace lleva a esta misma página: la marca aria-current="page" o su dirección es la de ahora. */
    function esPaginaActual(elemento) {
        var enlace = (elemento.closest && elemento.closest('a[href]')) || elemento;
        if (enlace.getAttribute('aria-current') === 'page') return true;
        var href = enlace.getAttribute('href');
        if (!href) return false;
        var destino = new URL(href, window.location.href);
        return destino.pathname === window.location.pathname && destino.search === window.location.search;
    }

    function inicioEnEstaPagina(recorrido) {
        var pasos = recorrido.pasos;
        var candidatos = [];
        for (var i = 0; i < pasos.length; i++) {
            if (pasos[i].aqui && (candidatos.length === 0 || (pasos[i - 1] && pasos[i - 1].navega))) candidatos.push(i);
        }
        if (candidatos.length === 0) return -1;
        // Se empieza más adelante solo si el usuario ya está en esa página: se ve el elemento de su paso y el enlace que lleva a ella no está
        // o es esta página. En una lista con pestañas, el botón de una fila se ve también en «Todos», donde hay que empezar por la pestaña.
        for (var j = candidatos.length - 1; j > 0; j--) {
            var enlace = buscarVisible(pasos[candidatos[j] - 1].ancla);
            if (buscarVisible(pasos[candidatos[j]].ancla) && (!enlace || esPaginaActual(enlace))) return candidatos[j];
        }
        return candidatos[0];
    }

    function iniciar(clave, desde, eligio) {
        if (activo && activo.isActive()) return;
        var continua = typeof desde === 'number';
        var recorrido = recorridos.filter(function (r) { return r.clave === clave; })[0];
        // Un paso guardado sigue solo su propio recorrido de tarea: en una pantalla que no lo tiene no se abre ningún otro.
        if (!recorrido && !continua) recorrido = recorridos.filter(function (r) { return !r.tarea; })[0];
        if (!recorrido || (continua && !recorrido.tarea)) return;
        var origen = document.activeElement;
        if (!recorrido.tarea) {
            iniciarPantalla(recorrido, origen);
            return;
        }
        // Desde la ayuda: el primer paso de esta pantalla (con la presentación si es el comienzo del recorrido). Si la pantalla tiene varias
        // páginas (pestañas) y el usuario ya está en la de más adelante, se empieza ahí: el paso que sigue a un enlace cuyo elemento está.
        if (typeof desde !== 'number') desde = inicioEnEstaPagina(recorrido);
        if (desde < 0 || desde >= recorrido.pasos.length || !recorrido.pasos[desde].aqui) return;
        iniciarTarea(recorrido, desde, origen, eligio);
    }

    // Con el cursor en un campo, Driver deja las teclas para el campo (las flechas mueven el cursor). Esc igual cierra el recorrido: las
    // ventanas que se abren con el cursor en su primer campo (el motivo de un bloqueo) dejaban a Esc sin efecto.
    window.addEventListener('keyup', function (e) {
        if (e.key !== 'Escape' || !activo || !activo.isActive()) return;
        var el = document.activeElement;
        if (el && (el.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(el.tagName))) activo.destroy();
    });

    document.addEventListener('erp-recorrido:iniciar', function (e) {
        iniciar(e.detail && e.detail.clave);
    });

    function despuesDeCargar(accion) {
        // Después de que la pantalla termine de armarse (asistentes y paneles que se muestran por JS).
        var correr = function () { setTimeout(accion, 150); };
        if (document.readyState === 'complete') correr();
        else window.addEventListener('load', correr);
    }

    // Desde el centro de ayuda: /Pantalla?recorrido=<clave>. Se quita el parámetro para que recargar no lo repita.
    var url = new URL(window.location.href);
    var pedido = url.searchParams.get('recorrido');
    if (pedido) {
        url.searchParams.delete('recorrido');
        history.replaceState(history.state, '', url.pathname + url.search + url.hash);
        // Los listados arman sus enlaces (filtros, orden, páginas) copiando la dirección, así que también copian ?recorrido=. Se les quita:
        // si no, tocar un filtro vuelve a empezar el recorrido en lugar de seguirlo, y después de terminarlo lo abre solo. En una pantalla
        // los recorridos se inician con botones, nunca con enlaces.
        document.querySelectorAll('a[href*="recorrido="]').forEach(function (enlace) {
            var destino = new URL(enlace.getAttribute('href'), window.location.href);
            if (destino.origin !== window.location.origin || !destino.searchParams.has('recorrido')) return;
            destino.searchParams.delete('recorrido');
            enlace.setAttribute('href', destino.pathname + destino.search + destino.hash);
        });
        if (pedidoDeOtraPantalla && pedidoDeOtraPantalla.clave === pedido) despuesDeCargar(function () { avisarOtraPantalla(pedidoDeOtraPantalla); });
        else despuesDeCargar(function () { iniciar(pedido); });
    } else {
        // Un recorrido de tarea que viene de la página anterior sigue en el paso guardado, si es de esta pantalla.
        var guardado = leerGuardado();
        if (guardado) despuesDeCargar(function () { iniciar(guardado.clave, guardado.paso, guardado.eligio); });
    }
})();
