/* Ayuda «¿Cómo funciona?» (ERP-UI-STANDARD §15 bis). El botón del encabezado abre la ayuda de la pantalla (<dialog data-erp-ayuda>) o,
   si la pantalla no tiene una, el panel general del layout (<dialog data-erp-ayuda-general>: buscador, guías de la pantalla y del módulo
   y enlace al centro de ayuda). Acá: abrir/cerrar, pestañas o la lista «¿Qué querés hacer?», ejemplos paso a paso, el buscador y los
   simuladores de las guías.
   Nada de esto lee ni guarda datos del negocio. */
(function () {
    'use strict';

    // ── Simuladores de las guías: el servidor calcula con la regla real; acá solo se muestra el resultado ──
    document.querySelectorAll('[data-ayuda-sim]').forEach(function (sim) {
        var url = sim.getAttribute('data-ayuda-sim');
        var error = sim.querySelector('[data-ayuda-sim-error]');
        var salidas = sim.querySelectorAll('[data-ayuda-sim-out]');
        var campos = Array.prototype.slice.call(sim.querySelectorAll('input[name]'));
        var pedido = null;
        var espera = 0;

        // Con un dato inválido o un error no queda a la vista el resultado anterior, que ya no corresponde a lo escrito.
        function sinResultado(mensaje) {
            salidas.forEach(function (celda) { celda.textContent = '—'; });
            error.textContent = mensaje;
            error.hidden = false;
        }

        function calcular() {
            if (pedido) pedido.abort();
            var invalido = campos.filter(function (c) { return !c.checkValidity(); })[0];
            if (invalido) {
                sinResultado(invalido.validationMessage);
                return;
            }
            var params = new URLSearchParams();
            campos.forEach(function (c) { params.set(c.name, c.value); });
            pedido = new AbortController();
            fetch(url + '?' + params.toString(), { signal: pedido.signal, headers: { Accept: 'application/json' } })
                .then(function (r) {
                    return r.json().then(function (cuerpo) {
                        if (!r.ok) throw new Error(cuerpo && cuerpo.error ? cuerpo.error : 'No se pudo calcular.');
                        return cuerpo;
                    });
                })
                .then(function (resultado) {
                    error.hidden = true;
                    salidas.forEach(function (celda) {
                        var valor = resultado[celda.getAttribute('data-ayuda-sim-out')];
                        celda.textContent = typeof valor === 'boolean'
                            ? (valor ? celda.getAttribute('data-si') : celda.getAttribute('data-no'))
                            : String(valor);
                    });
                })
                .catch(function (e) {
                    if (e.name === 'AbortError') return;
                    sinResultado(e.message || 'No se pudo calcular.');
                });
        }

        campos.forEach(function (c) {
            c.addEventListener('input', function () {
                clearTimeout(espera);
                espera = setTimeout(calcular, 250);
            });
        });

        // El primer cálculo, recién cuando el simulador se ve (puede estar en una pestaña o un diálogo cerrados).
        var observador = new IntersectionObserver(function (entradas) {
            if (!entradas.some(function (e) { return e.isIntersecting; })) return;
            observador.disconnect();
            calcular();
        });
        observador.observe(sim);
    });

    // ── Ejemplo paso a paso (importes fijos escritos en la vista) ──
    document.querySelectorAll('[data-ayuda-pasos]').forEach(function (bloque) {
        var pasos = Array.prototype.slice.call(bloque.querySelectorAll('[data-ayuda-paso]'));
        var anterior = bloque.querySelector('[data-ayuda-anterior]');
        var siguiente = bloque.querySelector('[data-ayuda-siguiente]');
        var contador = bloque.querySelector('[data-ayuda-contador]');
        var actual = 0;

        function mostrar(indice) {
            actual = Math.max(0, Math.min(pasos.length - 1, indice));
            pasos.forEach(function (paso, i) { paso.hidden = i !== actual; });
            contador.textContent = 'Paso ' + (actual + 1) + ' de ' + pasos.length;
            // aria-disabled (no disabled) para no perder el foco del teclado al llegar a un extremo.
            anterior.setAttribute('aria-disabled', actual === 0 ? 'true' : 'false');
            siguiente.setAttribute('aria-disabled', actual === pasos.length - 1 ? 'true' : 'false');
        }

        anterior.addEventListener('click', function () { mostrar(actual - 1); });
        siguiente.addEventListener('click', function () { mostrar(actual + 1); });
        mostrar(0);
    });

    // ── Buscador del panel: resultados mientras se escribe; sin JS, el formulario abre el centro de ayuda ──
    document.querySelectorAll('form[data-ayuda-buscador]').forEach(function (form) {
        var url = form.getAttribute('data-ayuda-buscador');
        var campo = form.querySelector('input[type="search"]');
        var contenedor = form.closest('[data-ayuda-buscador-raiz]') || form.parentElement;
        var lista = contenedor.querySelector('[data-ayuda-buscador-resultados]');
        var estado = contenedor.querySelector('[data-ayuda-buscador-estado]');
        // Lo que el panel muestra sin búsqueda (recorrido, guías de la pantalla y del módulo) se oculta mientras hay resultados.
        var dialogo = form.closest('dialog');
        var porDefecto = dialogo ? dialogo.querySelector('[data-ayuda-buscador-defecto]') : null;
        var pedido = null;

        function conResultados(hay) {
            lista.hidden = !hay;
            if (porDefecto) porDefecto.hidden = hay;
        }
        var espera = 0;

        function tramos(destino, partes) {
            partes.forEach(function (parte) {
                var nodo = parte.marca ? document.createElement('mark') : document.createTextNode(parte.texto);
                if (parte.marca) nodo.textContent = parte.texto;
                destino.appendChild(nodo);
            });
        }

        function mostrar(resultados, consulta) {
            lista.replaceChildren();
            resultados.forEach(function (r) {
                var item = document.createElement('li');
                var enlace = document.createElement('a');
                enlace.href = r.url;
                enlace.className = 'ayuda-resultado';
                var modulo = document.createElement('span');
                modulo.className = 'ayuda-resultado__modulo';
                modulo.textContent = r.modulo || '';
                var titulo = document.createElement('strong');
                titulo.className = 'ayuda-resultado__titulo';
                tramos(titulo, r.titulo);
                var resumen = document.createElement('span');
                resumen.className = 'ayuda-resultado__resumen';
                tramos(resumen, r.resumen);
                enlace.append(modulo, titulo, resumen);
                item.appendChild(enlace);
                lista.appendChild(item);
            });
            conResultados(resultados.length > 0);
            estado.textContent = resultados.length === 0
                ? 'No hay guías para «' + consulta + '». Probá con otra palabra.'
                : (resultados.length === 1 ? '1 guía encontrada.' : resultados.length + ' guías encontradas.');
        }

        function buscar() {
            var consulta = campo.value.trim();
            if (pedido) pedido.abort();
            if (consulta.length < 2) {
                lista.replaceChildren();
                conResultados(false);
                estado.textContent = '';
                return;
            }
            pedido = new AbortController();
            fetch(url + '?q=' + encodeURIComponent(consulta), { signal: pedido.signal, headers: { Accept: 'application/json' } })
                .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
                .then(function (resultados) { mostrar(resultados, consulta); })
                .catch(function (e) {
                    if (e.name === 'AbortError') return;
                    estado.textContent = 'No se pudo buscar. Tocá «Buscar» para abrir el centro de ayuda.';
                });
        }

        campo.addEventListener('input', function () {
            clearTimeout(espera);
            espera = setTimeout(buscar, 200);
        });
    });

    // ── Ventana de ayuda ──
    var dialogo = document.querySelector('dialog[data-erp-ayuda]') || document.querySelector('dialog[data-erp-ayuda-general]');
    if (!dialogo) return;

    // La ayuda propia de una pantalla recibe las acciones comunes del layout (recorrer la pantalla, centro de ayuda): no se repiten por vista.
    var acciones = document.getElementById('erp-ayuda-acciones');
    var panel = dialogo.querySelector('.lp-ayuda__panel');
    if (acciones && panel && dialogo.hasAttribute('data-erp-ayuda') && !panel.querySelector('[data-erp-ayuda-acciones]')) {
        panel.appendChild(acciones.content.cloneNode(true));
    }

    var pestanas = Array.prototype.slice.call(dialogo.querySelectorAll('[role="tab"]'));
    var cuerpo = dialogo.querySelector('.lp-ayuda__cuerpo');
    var abridor = null;

    // Lista «¿Qué querés hacer?» (más de cuatro guías, _DialogoGuias): cada tarea abre su guía en la misma ventana y «Todas las tareas»
    // vuelve a la lista, con el foco en la tarea de la que se venía.
    var lista = dialogo.querySelector('[data-ayuda-lista]');
    var ultimaTarea = null;

    function mostrarLista(enfocar) {
        if (!lista) return;
        dialogo.querySelectorAll('.ayuda-tarea').forEach(function (s) { s.hidden = true; });
        lista.hidden = false;
        cuerpo.scrollTop = 0;
        var destino = enfocar && ultimaTarea && document.contains(ultimaTarea) ? ultimaTarea : null;
        if (destino) destino.focus();
    }

    function mostrarTarea(boton) {
        var seccion = document.getElementById(boton.getAttribute('aria-controls'));
        if (!seccion) return;
        ultimaTarea = boton;
        lista.hidden = true;
        seccion.hidden = false;
        cuerpo.scrollTop = 0;
        var titulo = seccion.querySelector('.ayuda-tarea__titulo');
        if (titulo) titulo.focus();
    }

    var boton = document.getElementById('btn-ayuda');
    if (boton) {
        boton.setAttribute('aria-controls', dialogo.id);
        boton.closest('[data-ayuda-encabezado]').hidden = false;
    }

    function activar(pestana, enfocar) {
        pestanas.forEach(function (p) {
            var activa = p === pestana;
            p.setAttribute('aria-selected', activa ? 'true' : 'false');
            p.tabIndex = activa ? 0 : -1;
            document.getElementById(p.getAttribute('aria-controls')).hidden = !activa;
        });
        cuerpo.scrollTop = 0;
        if (enfocar) pestana.focus();
        pestana.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    }

    function abrir(origen) {
        abridor = origen;
        if (!dialogo.open) dialogo.showModal();
        document.documentElement.classList.add('lp-sin-scroll');
        if (pestanas.length) activar(pestanas[0], true);
        if (lista) {
            ultimaTarea = null;
            mostrarLista(false);
            var primera = lista.querySelector('[data-ayuda-abrir-guia]');
            if (primera) primera.focus();
        }
        // Cada módulo puede llevar la ayuda a un punto concreto (p. ej. un campo del formulario).
        dialogo.dispatchEvent(new CustomEvent('erp-ayuda:abierta', { detail: { origen: origen } }));
    }

    document.addEventListener('click', function (e) {
        var disparador = e.target.closest('[data-erp-ayuda-abrir]');
        if (disparador) abrir(disparador);
    });

    dialogo.addEventListener('click', function (e) {
        // Clic en el fondo oscuro (el propio <dialog>) o en el botón de cerrar.
        if (e.target === dialogo || e.target.closest('[data-erp-ayuda-cerrar]')) dialogo.close();

        var tarea = e.target.closest('[data-ayuda-abrir-guia]');
        if (tarea && lista) mostrarTarea(tarea);
        if (e.target.closest('[data-ayuda-volver]')) mostrarLista(true);

        // «Recorrer esta pantalla»: cierra la ayuda y empieza el recorrido (erp-recorrido.js).
        var recorrer = e.target.closest('[data-erp-recorrido-iniciar]');
        if (recorrer) {
            abridor = null;
            dialogo.close();
            document.dispatchEvent(new CustomEvent('erp-recorrido:iniciar', {
                detail: { clave: recorrer.getAttribute('data-erp-recorrido-iniciar') || null }
            }));
        }
    });
    dialogo.addEventListener('close', function () {
        document.documentElement.classList.remove('lp-sin-scroll');
        if (abridor && document.contains(abridor)) abridor.focus();
    });

    pestanas.forEach(function (pestana, i) {
        pestana.addEventListener('click', function () { activar(pestana, false); });
        pestana.addEventListener('keydown', function (e) {
            var destino = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: pestanas.length - 1 }[e.key];
            if (destino === undefined) return;
            e.preventDefault();
            activar(pestanas[(destino + pestanas.length) % pestanas.length], true);
        });
    });
})();
