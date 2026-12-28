// Buscador de localidad con la lista oficial (Georef, guardada en la base del ERP): sugiere mientras se escribe y, al
// elegir, completa la provincia. Es una sugerencia: se puede dejar escrita otra localidad.
//   <input data-localidad data-localidad-provincia="#Provincia" autocomplete="off">
// data-localidad-provincia (opcional) es el campo de provincia, buscado primero en el mismo formulario: con un valor, las
// sugerencias son de esa provincia, y al elegir una localidad de otra, se cambia.
// Arranca por delegación (focusin): sirve en paneles y diálogos cargados por AJAX y no registra nada dos veces.
// La lista es un popover manual en la capa superior: no la recortan una tarjeta con overflow, un panel animado ni un
// <dialog>. El campo es role="combobox" con aria-activedescendant (patrón de la APG). Flechas eligen; Enter toma la opción
// marcada sin enviar el formulario; Escape cierra solo la lista. Al elegir se lanza change (no input) en los dos campos.
// Las opciones se arman con textContent. El servidor sigue validando lo que se guarda.
(function () {
    'use strict';

    var RUTA = '/api/localidades/buscar';
    var ESPERA_MS = 200;
    var MINIMO = 2;
    var CANTIDAD = 10;
    var MARGEN = 8;
    var ALTO_MAXIMO = 320;
    var ANCHO_MINIMO = 288;
    var conPopover = typeof HTMLElement !== 'undefined' && Object.prototype.hasOwnProperty.call(HTMLElement.prototype, 'popover');
    var estados = new WeakMap();
    var contador = 0;

    function letras(texto) {
        return String(texto || '').replace(/[^\p{L}\p{N}]/gu, '').length;
    }

    function provinciaDe(input) {
        var selector = input.getAttribute('data-localidad-provincia');
        if (!selector) return null;
        try {
            var ambito = input.form || input.closest('dialog, [role="dialog"]');
            return (ambito && ambito.querySelector(selector)) || document.querySelector(selector);
        } catch (e) {
            return null;
        }
    }

    function preparar(input) {
        var estado = estados.get(input);
        if (estado) return estado;

        var id = 'erp-sugerencias-' + (++contador);
        var capa = document.createElement('div');
        capa.className = 'erp-sugerencias';
        var lista = document.createElement('div');
        lista.id = id;
        lista.setAttribute('role', 'listbox');
        var etiqueta = input.labels && input.labels[0] ? input.labels[0].textContent.trim() : '';
        lista.setAttribute('aria-label', 'Sugerencias de ' + (etiqueta || 'localidad').toLowerCase());
        var vacio = document.createElement('p');
        vacio.className = 'erp-sugerencias__vacio';
        vacio.textContent = 'No está en la lista oficial. Podés dejarla así.';
        vacio.hidden = true;
        capa.append(lista, vacio);
        if (conPopover) capa.setAttribute('popover', 'manual');
        else capa.hidden = true;

        var aviso = document.createElement('span');
        aviso.className = 'sr-only';
        aviso.setAttribute('aria-live', 'polite');

        // Dentro del diálogo o panel modal del campo: fuera de él quedaría inerte u oculto para el lector de pantalla.
        var contenedor = input.closest('dialog, [role="dialog"], [aria-modal="true"]') || document.body;
        contenedor.append(capa, aviso);

        input.setAttribute('role', 'combobox');
        input.setAttribute('aria-autocomplete', 'list');
        input.setAttribute('aria-expanded', 'false');
        input.setAttribute('aria-controls', id);
        input.dataset.localidadLista = '1';

        estado = {
            input: input, capa: capa, lista: lista, vacio: vacio, aviso: aviso,
            opciones: [], activa: -1, abierta: false, temporizador: 0, pedido: null, secuencia: 0,
            seguir: null
        };
        estados.set(input, estado);

        input.addEventListener('input', function () { programar(estado); });
        input.addEventListener('keydown', function (e) { teclado(estado, e); });
        input.addEventListener('blur', function () { cerrar(estado); });
        // El clic no le saca el foco al campo: así la lista no se cierra antes de elegir.
        capa.addEventListener('mousedown', function (e) { e.preventDefault(); });
        lista.addEventListener('click', function (e) {
            var opcion = e.target instanceof Element ? e.target.closest('[role="option"]') : null;
            if (opcion) elegir(estado, Number(opcion.dataset.indice));
        });
        return estado;
    }

    function programar(estado) {
        window.clearTimeout(estado.temporizador);
        estado.secuencia++;
        if (estado.pedido) estado.pedido.abort();
        var texto = estado.input.value.trim();
        if (letras(texto) < MINIMO) {
            cerrar(estado);
            return;
        }
        estado.temporizador = window.setTimeout(function () { buscar(estado); }, ESPERA_MS);
    }

    function buscar(estado) {
        var texto = estado.input.value.trim();
        if (letras(texto) < MINIMO) return;
        if (estado.pedido) estado.pedido.abort();
        var control = new AbortController();
        estado.pedido = control;
        var numero = ++estado.secuencia;
        var provincia = provinciaDe(estado.input);
        var url = RUTA + '?q=' + encodeURIComponent(texto) + '&take=' + CANTIDAD
            + (provincia && provincia.value ? '&provincia=' + encodeURIComponent(provincia.value) : '');

        fetch(url, { headers: { Accept: 'application/json' }, credentials: 'same-origin', signal: control.signal })
            .then(function (r) {
                if (!r.ok) return Promise.reject(new Error('HTTP ' + r.status));
                // Sin la lista descargada el campo es texto libre: no se dice «no está en la lista».
                var sinLista = r.headers.get('X-Lista-Oficial') === 'sin-descargar';
                return r.json().then(function (datos) { return { datos: datos, sinLista: sinLista }; });
            })
            .then(function (respuesta) {
                // Una respuesta vieja (se siguió escribiendo) o con el campo ya sin foco no se muestra.
                if (numero !== estado.secuencia || document.activeElement !== estado.input) return;
                var datos = Array.isArray(respuesta.datos) ? respuesta.datos : [];
                if (respuesta.sinLista && datos.length === 0) {
                    cerrar(estado);
                    return;
                }
                mostrar(estado, datos);
            })
            .catch(function (error) {
                if (error && error.name === 'AbortError') return;
                if (numero === estado.secuencia) cerrar(estado);
            })
            .finally(function () {
                if (estado.pedido === control) estado.pedido = null;
            });
    }

    function mostrar(estado, datos) {
        estado.opciones = datos.filter(function (d) { return d && typeof d.nombre === 'string' && d.nombre; });
        estado.activa = -1;
        estado.input.removeAttribute('aria-activedescendant');
        estado.lista.replaceChildren();
        estado.opciones.forEach(function (d, i) {
            var opcion = document.createElement('div');
            opcion.id = estado.lista.id + '-' + i;
            opcion.className = 'erp-sugerencias__opcion';
            opcion.setAttribute('role', 'option');
            opcion.setAttribute('aria-selected', 'false');
            opcion.dataset.indice = String(i);
            var nombre = document.createElement('span');
            nombre.className = 'erp-sugerencias__nombre';
            nombre.textContent = d.nombre;
            var dato = document.createElement('span');
            dato.className = 'erp-sugerencias__dato';
            dato.textContent = [d.departamento, d.provincia].filter(function (x) { return typeof x === 'string' && x; }).join(' · ');
            opcion.append(nombre, dato);
            estado.lista.append(opcion);
        });
        var cantidad = estado.opciones.length;
        estado.lista.hidden = cantidad === 0;
        estado.vacio.hidden = cantidad > 0;
        estado.aviso.textContent = cantidad === 0
            ? 'No está en la lista oficial.'
            : cantidad + (cantidad === 1 ? ' sugerencia' : ' sugerencias') + '. Elegí con las flechas y Enter.';
        abrir(estado);
    }

    function abrir(estado) {
        if (!estado.abierta) {
            if (conPopover) {
                try { estado.capa.showPopover(); } catch (e) { return; }
            } else {
                estado.capa.hidden = false;
            }
            estado.abierta = true;
            estado.input.setAttribute('aria-expanded', 'true');
            // Desplazar la propia lista no la mueve.
            estado.seguir = function (e) {
                if (e && e.target instanceof Node && estado.capa.contains(e.target)) return;
                ubicar(estado);
            };
            window.addEventListener('resize', estado.seguir);
            window.addEventListener('scroll', estado.seguir, true);
            if (window.visualViewport) {
                window.visualViewport.addEventListener('resize', estado.seguir);
                window.visualViewport.addEventListener('scroll', estado.seguir);
            }
        }
        ubicar(estado);
    }

    function cerrar(estado) {
        window.clearTimeout(estado.temporizador);
        if (!estado.abierta) return;
        estado.abierta = false;
        if (conPopover) {
            if (estado.capa.matches(':popover-open')) estado.capa.hidePopover();
        } else {
            estado.capa.hidden = true;
        }
        estado.activa = -1;
        estado.input.setAttribute('aria-expanded', 'false');
        estado.input.removeAttribute('aria-activedescendant');
        window.removeEventListener('resize', estado.seguir);
        window.removeEventListener('scroll', estado.seguir, true);
        if (window.visualViewport) {
            window.visualViewport.removeEventListener('resize', estado.seguir);
            window.visualViewport.removeEventListener('scroll', estado.seguir);
        }
    }

    // Debajo del campo y con su ancho; arriba si abajo no entra y arriba hay más lugar (como el teclado del teléfono).
    function ubicar(estado) {
        var input = estado.input;
        if (!input.isConnected) {
            cerrar(estado);
            return;
        }
        var r = input.getBoundingClientRect();
        if (r.width === 0 && r.height === 0) {
            cerrar(estado);
            return;
        }
        var vv = window.visualViewport;
        var techo = vv ? vv.offsetTop : 0;
        var piso = vv ? vv.offsetTop + vv.height : window.innerHeight;
        var anchoVentana = document.documentElement.clientWidth || window.innerWidth;
        // Un campo angosto (envío del cotizador) no parte en tres renglones los nombres largos.
        var ancho = Math.min(Math.max(r.width, ANCHO_MINIMO), anchoVentana - 2 * MARGEN);
        var capa = estado.capa;
        capa.style.width = ancho + 'px';
        capa.style.left = Math.min(Math.max(MARGEN, r.left), anchoVentana - ancho - MARGEN) + 'px';

        var abajo = piso - r.bottom - MARGEN;
        var arriba = r.top - techo - MARGEN;
        capa.style.maxHeight = ALTO_MAXIMO + 'px';
        var alto = capa.offsetHeight;
        var haciaArriba = alto > abajo && arriba > abajo;
        capa.style.maxHeight = Math.max(96, Math.min(ALTO_MAXIMO, haciaArriba ? arriba : abajo)) + 'px';
        alto = capa.offsetHeight;
        capa.style.top = (haciaArriba ? Math.max(techo + MARGEN, r.top - alto - 4) : r.bottom + 4) + 'px';
        capa.dataset.lado = haciaArriba ? 'arriba' : 'abajo';
    }

    function marcar(estado, indice) {
        var opciones = estado.lista.querySelectorAll('[role="option"]');
        estado.activa = indice;
        opciones.forEach(function (o, i) { o.setAttribute('aria-selected', i === indice ? 'true' : 'false'); });
        var activa = opciones[indice];
        if (activa) {
            estado.input.setAttribute('aria-activedescendant', activa.id);
            activa.scrollIntoView({ block: 'nearest' });
        } else {
            estado.input.removeAttribute('aria-activedescendant');
        }
    }

    function teclado(estado, e) {
        if (e.isComposing) return;
        var cantidad = estado.opciones.length;
        switch (e.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                if (!estado.abierta) {
                    if (e.key === 'ArrowDown' && letras(estado.input.value) >= MINIMO) {
                        e.preventDefault();
                        window.clearTimeout(estado.temporizador);
                        buscar(estado);
                    }
                    return;
                }
                e.preventDefault();
                if (cantidad === 0) return;
                var paso = e.key === 'ArrowDown' ? 1 : -1;
                marcar(estado, estado.activa < 0
                    ? (paso > 0 ? 0 : cantidad - 1)
                    : (estado.activa + paso + cantidad) % cantidad);
                return;
            case 'Enter':
                if (estado.abierta && estado.activa >= 0) {
                    // Ni envía el formulario ni avanza el paso del asistente.
                    e.preventDefault();
                    e.stopPropagation();
                    elegir(estado, estado.activa);
                } else {
                    cerrar(estado);
                }
                return;
            case 'Escape':
                if (estado.abierta) {
                    // Cierra solo la lista: no el diálogo, el panel ni la página.
                    e.preventDefault();
                    e.stopPropagation();
                    cerrar(estado);
                }
                return;
            case 'Tab':
                cerrar(estado);
                return;
        }
    }

    function elegir(estado, indice) {
        var dato = estado.opciones[indice];
        if (!dato) return;
        cerrar(estado);
        estado.secuencia++;
        var input = estado.input;
        input.value = dato.nombre;
        input.dispatchEvent(new Event('change', { bubbles: true }));
        estado.aviso.textContent = 'Elegida: ' + dato.nombre + (dato.provincia ? ', ' + dato.provincia : '') + '.';

        var provincia = provinciaDe(input);
        if (provincia && dato.provincia && provincia.value !== dato.provincia) {
            if (provincia instanceof HTMLSelectElement && window.TheBury && TheBury.asegurarOpcion) {
                TheBury.asegurarOpcion(provincia, dato.provincia);
            }
            provincia.value = dato.provincia;
            provincia.dispatchEvent(new Event('change', { bubbles: true }));
        }
    }

    function esCampo(objetivo) {
        return objetivo instanceof HTMLInputElement && objetivo.hasAttribute('data-localidad')
            && !objetivo.readOnly && !objetivo.disabled;
    }

    document.addEventListener('focusin', function (e) {
        if (esCampo(e.target)) preparar(e.target);
    });

    // Un campo que ya tenía el foco antes de que cargara el script se prepara con lo primero que se escribe.
    document.addEventListener('input', function (e) {
        if (esCampo(e.target) && !estados.has(e.target)) programar(preparar(e.target));
    });
})();
