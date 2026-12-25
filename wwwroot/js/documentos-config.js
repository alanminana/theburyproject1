/* Configuración → Documentos: editores (plantilla, regla, paquete, tipo, empresa) y buscador de variables. Solo presentación: lo que
   se escribe lo valida y lo guarda el servidor. Va ANTES de configuracion-general.js, que toma como «guardado» el formulario
   tal como queda después de este script; al pulsar «Descartar» avisa con cfg:restablecido y acá se vuelve a dibujar. */
(function () {
    'use strict';

    var pagina = document.querySelector('[data-doc-page]');
    if (!pagina) return;
    var form = pagina.querySelector('form[data-cfg-form]');

    function $(id) {
        return document.getElementById(id);
    }

    function $$(selector, root) {
        return Array.prototype.slice.call((root || pagina).querySelectorAll(selector));
    }

    function crear(etiqueta, propiedades, hijos) {
        var nodo = Object.assign(document.createElement(etiqueta), propiedades);
        (hijos || []).forEach(function (h) { nodo.append(h); });
        return nodo;
    }

    // Un campo cambió por código: avisa como si lo hubieran escrito, para que la barra «sin guardar» se entere.
    function avisarCambio(campo) {
        campo.dispatchEvent(new Event('input', { bubbles: true }));
    }

    // Escribe solo si cambió: un lector de pantalla no repite un aviso que sigue igual.
    function decir(nodo, texto) {
        if (nodo.textContent !== texto) nodo.textContent = texto;
    }

    function sinAcentos(texto) {
        return texto.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
    }

    // Separa y vuelve a unir como DocumentoConfiguracionService.NormalizarLista.
    function separar(lista) {
        return lista.split(/[,;]/).map(function (x) { return x.trim(); }).filter(Boolean);
    }

    function alRestablecer(dibujar) {
        document.addEventListener('cfg:restablecido', dibujar);
    }

    // ── Común a los editores ──

    // Apagar «Activa»: la consecuencia aparece al lado y se vuelve a pedir confirmación al guardar.
    $$('[data-doc-al-desactivar]').forEach(function (aviso) {
        var activa = $(aviso.dataset.docAlDesactivar);
        function pintar() {
            aviso.hidden = activa.checked;
            if (activa.checked) form.removeAttribute('data-confirm-message');
            else form.setAttribute('data-confirm-message', aviso.textContent.trim());
        }
        activa.addEventListener('change', pintar);
        alRestablecer(pintar);
        pintar();
    });

    // Campo que depende de otro. Con data-doc-si-valor, oculto tampoco se envía ni se valida; sin él, si ya tiene un dato queda a la vista.
    $$('[data-doc-si]').forEach(function (caja) {
        var control = $(caja.dataset.docSi);
        var campo = caja.querySelector('input');
        var valor = caja.dataset.docSiValor;
        function pintar() {
            caja.hidden = valor ? control.value !== valor : !control.checked && campo.value === '';
            if (valor) campo.disabled = caja.hidden;
        }
        control.addEventListener('change', pintar);
        alRestablecer(pintar);
        pintar();
    });

    // Código interno de algo nuevo: sigue al nombre hasta que se lo escribe a mano.
    $$('[data-doc-codigo]').forEach(function (codigo) {
        var nombre = $('Nombre');
        function proponer() {
            return sinAcentos(nombre.value).toUpperCase().replace(/[^A-Z0-9]+/g, '_').replace(/^_|_$/g, '').slice(0, 50);
        }
        var propio = codigo.value !== '' && codigo.value !== proponer();
        nombre.addEventListener('input', function () { if (!propio) codigo.value = proponer(); });
        codigo.addEventListener('input', function () { propio = codigo.value !== ''; });
        alRestablecer(function () { propio = codigo.value !== '' && codigo.value !== proponer(); });
    });

    // Número de ejemplo de un tipo de documento.
    $$('[data-doc-ejemplo]').forEach(function (salida) {
        var prefijo = $(salida.dataset.docEjemplo);
        function pintar() { salida.textContent = prefijo.value.trim().toUpperCase() + salida.dataset.sufijo; }
        prefijo.addEventListener('input', pintar);
        alRestablecer(pintar);
    });

    ({ plantilla: iniciarPlantilla, regla: iniciarRegla, paquete: iniciarPaquete, variables: iniciarVariables }[pagina.dataset.docPage] || function () { })();

    // ── Plantilla ──
    function iniciarPlantilla() {
        var contenido = $('doc-contenido');
        var requeridas = $('doc-requeridas');
        var auxiliar = $('doc-previa');
        auxiliar.addEventListener('submit', function (e) { e.preventDefault(); }); // Enter en un buscador no envía nada

        // Insertar un dato o un formato donde está el cursor; al final si todavía no se tocó el texto.
        var tocado = false;
        contenido.addEventListener('focus', function () { tocado = true; });
        $$('[data-doc-insertar]').forEach(function (boton) {
            boton.addEventListener('click', function () {
                var texto = boton.dataset.docInsertar;
                var inicio = tocado ? contenido.selectionStart : contenido.value.length;
                var fin = tocado ? contenido.selectionEnd : inicio;
                if (texto.indexOf('@@admin') === 0) {
                    // Va siempre en el primer renglón, una sola vez.
                    if (/^\s*@@admin/i.test(contenido.value)) { contenido.focus(); return; }
                    inicio = fin = 0;
                } else if (/^(@@|\*\* |\^\^ |>> |\{\{#)/.test(texto) && inicio > 0 && contenido.value.charAt(inicio - 1) !== '\n') {
                    texto = '\n' + texto; // el formato empieza en su propio renglón
                }
                contenido.focus();
                contenido.setRangeText(texto, inicio, fin, 'end');
                avisarCambio(contenido);
            });
        });

        // Buscador de datos: abre los grupos con resultados.
        var buscar = $('doc-datos-buscar');
        var vacio = pagina.querySelector('[data-doc-datos-vacio]');
        buscar.addEventListener('input', function () {
            var q = sinAcentos(buscar.value.trim());
            var hay = 0;
            $$('.doc-datos__grupo').forEach(function (grupo) {
                var enGrupo = 0;
                $$('[data-doc-insertar]', grupo).forEach(function (b) {
                    b.hidden = q !== '' && sinAcentos(b.textContent + ' ' + b.dataset.docInsertar).indexOf(q) < 0;
                    if (!b.hidden) enGrupo++;
                });
                grupo.hidden = enGrupo === 0;
                grupo.open = q !== '' && enGrupo > 0;
                hay += enGrupo;
            });
            decir(vacio, hay ? '' : 'Ningún dato coincide.');
        });

        // «Qué cambiaste» solo tiene sentido si cambió el texto o sus datos obligatorios: es lo que crea una versión.
        var comentario = pagina.querySelector('[data-doc-comentario]');
        var rechazado = form.dataset.cfgRechazado === 'si';
        function pintarComentario() {
            if (comentario) comentario.hidden = !rechazado && contenido.value === contenido.defaultValue && requeridas.value === requeridas.defaultValue;
        }

        // Datos obligatorios: fichas por nombre sobre la lista de códigos que se guarda. Sin tocarla, viaja como estaba.
        var fichas = pagina.querySelector('[data-doc-fichas]');
        var elegir = $('doc-dato');
        var resumen = fichas.closest('details').querySelector('.erp-seccion__resumen');
        var nombres = {};
        Array.from(elegir.options).forEach(function (o) { if (o.value) nombres[o.value] = o.textContent.trim(); });
        $$('[data-ruta]', fichas).forEach(function (li) { nombres[li.dataset.ruta] = li.firstElementChild.textContent; });

        function pintarFichas() {
            var rutas = separar(requeridas.value);
            fichas.replaceChildren.apply(fichas, rutas.map(function (ruta) {
                var quitar = crear('button', { type: 'button', className: 'btn-erp-ghost btn-erp-sm', textContent: 'Quitar' });
                quitar.setAttribute('aria-label', 'Quitar ' + (nombres[ruta] || ruta));
                quitar.addEventListener('click', function () {
                    guardarRequeridas(separar(requeridas.value).filter(function (r) { return r !== ruta; }));
                    elegir.focus();
                });
                return crear('li', {}, [crear('span', { textContent: nombres[ruta] || ruta }), quitar]);
            }));
            resumen.textContent = rutas.length === 0 ? 'Ninguno' : rutas.length === 1 ? nombres[rutas[0]] || rutas[0] : rutas.length + ' datos';
        }

        function guardarRequeridas(rutas) {
            requeridas.value = rutas.join(',');
            pintarFichas();
            avisarCambio(requeridas);
        }

        pagina.querySelector('[data-doc-agregar]').addEventListener('click', function () {
            var rutas = separar(requeridas.value);
            if (elegir.value && rutas.indexOf(elegir.value) < 0) guardarRequeridas(rutas.concat(elegir.value));
            elegir.value = '';
            elegir.focus();
        });

        // Vista previa: se actualiza sola poco después de dejar de escribir.
        var previa = pagina.querySelector('[data-doc-previa]');
        var hoja = previa.querySelector('[data-doc-previa-hoja]');
        var avisos = previa.querySelector('[data-doc-previa-avisos]');
        var origen = previa.querySelector('[data-doc-previa-origen]');
        var momento = $('doc-prev-evento');
        var operacion = $('doc-prev-operacion');
        var otra = previa.querySelector('[data-doc-previa-otra]');
        var numero = $('doc-prev-numero');
        var PARAMETRO = { 1: 'ventaId', 2: 'pagoCuotaId', 3: 'cotizacionId' }; // por AnclaDocumento del momento

        function ancla() {
            return momento.selectedOptions[0].dataset.ancla;
        }

        function ofrecerOperaciones() {
            Array.from(operacion.options).forEach(function (o) {
                o.hidden = o.disabled = !!o.dataset.ancla && o.dataset.ancla !== ancla();
            });
            if (operacion.selectedOptions[0].disabled) operacion.value = '';
            otra.hidden = operacion.value !== 'otra';
        }

        function datosPrevia() {
            var datos = new FormData();
            datos.append('contenido', contenido.value);
            datos.append('variablesRequeridas', requeridas.value);
            datos.append('evento', momento.value);
            datos.append('firmantes', $('FirmantesRequeridos').value);
            var id = operacion.value === 'otra' ? numero.value : operacion.value;
            if (id) datos.append(PARAMETRO[ancla()], id);
            if (form.elements.Id) datos.append('plantillaId', form.elements.Id.value); // para la auditoría de la vista previa con datos reales
            datos.append('__RequestVerificationToken', form.elements.__RequestVerificationToken.value);
            return datos;
        }

        function nombrar(rutas) {
            return rutas.map(function (r) { return nombres[r] || r; }).join(', ');
        }

        function pintarAvisos(d) {
            var lista = (d.errores || []).map(function (texto) { return { error: true, texto: texto }; });
            if ((d.requeridasFaltantes || []).length) lista.push({ error: true, texto: 'Falta un dato obligatorio, así que no se generaría: ' + nombrar(d.requeridasFaltantes) + '.' });
            var sinValor = (d.noResueltas || []).filter(function (r) { return nombres[r]; }); // las que no existen ya vienen en los errores
            if (sinValor.length) lista.push({ texto: 'No tiene valor cuando ' + momento.selectedOptions[0].textContent.trim() + ': ' + nombrar(sinValor) + '.' });
            if ((d.vacias || []).length) lista.push({ texto: 'Queda vacío: ' + nombrar(d.vacias) + '.' });
            if (d.documentoDePrueba) lista.push({ error: true, texto: 'DOCUMENTO DE PRUEBA de un crédito en dólares: solo informativo, sin validez legal (textos pendientes de aprobación).' });
            var huella = JSON.stringify(lista);
            if (avisos.dataset.huella === huella) return;
            avisos.dataset.huella = huella;
            avisos.replaceChildren.apply(avisos, lista.map(function (a) {
                return crear('p', { className: a.error ? 'doc-aviso doc-aviso--error' : 'doc-aviso', textContent: a.texto });
            }));
        }

        var pedido = 0;
        function refrescar() {
            var este = ++pedido;
            if (!contenido.value.trim()) {
                pintarAvisos({});
                hoja.replaceChildren(crear('p', { className: 'doc-hoja__vacia', textContent: 'Acá vas a ver cómo queda mientras escribís.' }));
                return;
            }
            fetch(previa.dataset.url, { method: 'POST', body: datosPrevia(), credentials: 'same-origin' })
                .then(function (r) {
                    if (!r.ok && r.status !== 403) throw new Error(); // 403: sin permiso para ver esa operación; trae el motivo
                    return r.json();
                })
                .then(function (d) {
                    if (este !== pedido) return; // ya hay un texto más nuevo en camino
                    if (!d.success) { pintarAvisos({ errores: [d.message || 'No se pudo armar la vista previa.'] }); return; }
                    pintarAvisos(d);
                    decir(origen, d.datosReales ? 'Con datos reales' + (operacion.value === 'otra' ? '' : ': ' + operacion.selectedOptions[0].textContent.trim()) : 'Con datos de ejemplo');
                    dibujarHoja(hoja, d.texto || '');
                })
                .catch(function () {
                    if (este === pedido) pintarAvisos({ errores: ['No se pudo actualizar la vista previa. Lo que escribiste sigue acá.'] });
                });
        }

        var espera = 0;
        [contenido, requeridas].forEach(function (campo) {
            campo.addEventListener('input', function () {
                pintarComentario();
                clearTimeout(espera);
                espera = setTimeout(refrescar, 900);
            });
        });
        momento.addEventListener('change', function () { ofrecerOperaciones(); refrescar(); });
        operacion.addEventListener('change', function () {
            ofrecerOperaciones();
            if (operacion.value === 'otra') numero.focus();
            else refrescar();
        });
        numero.addEventListener('change', refrescar);

        $('doc-preview-pdf-btn').addEventListener('click', function (e) {
            window.docVistaPrevia('Así se imprime', fetch(e.currentTarget.dataset.url, { method: 'POST', body: datosPrevia(), credentials: 'same-origin' })
                .then(function (r) {
                    if (r.ok) return r.blob();
                    return r.text().then(function (m) { throw new Error(m); });
                }));
        });

        alRestablecer(function () {
            pintarFichas();
            pintarComentario();
            refrescar();
        });
        pintarFichas();
        pintarComentario();
        ofrecerOperaciones();
        refrescar();
    }

    // El texto ya completado, con la disposición de DocumentoLayout a grandes rasgos: el PDF es el que muestra la hoja exacta.
    function dibujarHoja(hoja, texto) {
        var destino = document.createDocumentFragment();
        var columnas = null;
        texto.replace(/\r\n/g, '\n').split('\n').forEach(function (linea) {
            var t = linea.trim();
            var en = columnas ? columnas.lastChild : destino;
            if (/^@@cols\b/.test(t)) {
                columnas = crear('div', { className: 'doc-hoja__columnas' }, [crear('div')]);
                destino.append(columnas);
            } else if (/^@@col\b/.test(t) && columnas) {
                columnas.append(crear('div'));
            } else if (/^@@fincols\b/.test(t)) {
                columnas = null;
            } else if (/^@@linea\b/.test(t)) {
                en.append(crear('hr'));
            } else if (/^@@salto\b/.test(t)) {
                en.append(crear('p', { className: 'doc-hoja__salto', textContent: 'Página nueva' }));
            } else if (/^@@firmas\b/.test(t)) {
                en.append(crear('p', { className: 'doc-hoja__salto', textContent: 'Firmas' }));
            } else if (t.indexOf('@@') !== 0) {
                var marca = /^(\*\*|\^\^|>>) /.exec(t);
                en.append(crear('p', {
                    className: marca ? { '**': 'doc-hoja__negrita', '^^': 'doc-hoja__centro', '>>': 'doc-hoja__derecha' }[marca[1]] : '',
                    textContent: (marca ? t.slice(3) : linea).replace(/¦/g, ' | ')
                }));
            }
        });
        hoja.replaceChildren(destino);
    }

    // ── Regla ──
    function iniciarRegla() {
        // Qué se genera: una sola lista para los dos campos que se guardan.
        var destino = $('doc-destino');
        var nombre = $('Nombre');
        var nombrePropio = nombre.value !== '';
        nombre.addEventListener('input', function () { nombrePropio = nombre.value !== ''; });
        destino.addEventListener('change', function () {
            var partes = destino.value.split(':');
            $('PlantillaDocumentoId').value = partes[0] === 'plantilla' ? partes[1] : '';
            $('PaqueteDocumentalId').value = partes[0] === 'paquete' ? partes[1] : '';
            if (!nombrePropio) nombre.value = destino.selectedOptions[0].dataset.nombre || '';
        });

        // Condiciones: filas «dato · comparación · valor» sobre el JSON que se guarda. Solo guían: valida el servidor.
        var SIN_VALOR = ['existe', 'verdadero', 'falso'];
        // Mismos textos que DocumentosConfigUi.TextoOperador, para que la regla se lea igual en la lista y en el editor.
        var TEXTO = {
            igual: 'es', distinto: 'no es', mayor: 'es mayor que', mayorIgual: 'es mayor o igual que', menor: 'es menor que',
            menorIgual: 'es menor o igual que', contiene: 'contiene', en: 'es alguno de estos', noEn: 'no es ninguno de estos',
            existe: 'está cargado', verdadero: 'sí', falso: 'no'
        };
        // Comparaciones por tipo de dato: espejo de OperadoresDocumento.Permitidos.
        var OPERADORES = {
            1: ['igual', 'distinto', 'contiene', 'en', 'noEn', 'existe'],
            2: ['igual', 'distinto', 'mayor', 'mayorIgual', 'menor', 'menorIgual', 'en', 'noEn', 'existe'],
            3: ['verdadero', 'falso', 'existe'],
            4: ['igual', 'distinto', 'mayor', 'mayorIgual', 'menor', 'menorIgual', 'existe']
        };
        var catalogo = JSON.parse($('doc-catalog').textContent);
        var evento = $('doc-evento');
        var json = $('doc-condicion-json');
        var lista = $('doc-cond-rows');
        var union = $('doc-grupo-op');
        var crudo = $('doc-cond-raw');
        var aviso = $('doc-cond-aviso');
        var filas = [];
        var unionGuardada = 'todas';

        function campoDe(ruta) {
            return catalogo.campos.find(function (c) { return c.ruta === ruta; });
        }

        function sirve(campo) {
            var ancla = catalogo.eventos.find(function (e) { return e.codigo === evento.value; }).ancla;
            return !campo || !campo.anclas || campo.anclas.indexOf(ancla) >= 0;
        }

        function opcion(valor, texto) {
            return new Option(texto, valor);
        }

        // Una fila: `guardada` es la condición tal como vino; se reescribe solo si se la toca.
        function nuevaFila(guardada) {
            var dato = crear('select', { className: 'select-erp', required: true });
            var operador = crear('select', { className: 'select-erp' });
            var valor = crear('div', { className: 'doc-condicion__valor' });
            var quitar = crear('button', { type: 'button', className: 'btn-erp-ghost btn-erp-sm', textContent: 'Quitar' });
            var li = crear('li', { className: 'doc-condicion' }, [dato, operador, valor, quitar]);
            var fila = { li: li, guardada: guardada, dato: dato, quitar: quitar };
            dato.setAttribute('aria-label', 'Dato');
            operador.setAttribute('aria-label', 'Comparación');

            fila.ofrecerDatos = function () {
                var actual = dato.value || (guardada && guardada.campo) || '';
                dato.replaceChildren(opcion('', 'Elegí un dato'));
                var grupos = {};
                catalogo.campos.forEach(function (c) {
                    if (!sirve(c) && c.ruta !== actual) return;
                    if (!grupos[c.grupo]) dato.append(grupos[c.grupo] = crear('optgroup', { label: c.grupo }));
                    grupos[c.grupo].append(opcion(c.ruta, c.nombre));
                });
                if (actual && !campoDe(actual)) dato.append(opcion(actual, actual));
                dato.value = actual;
            };

            function ofrecerOperadores(elegido) {
                var campo = campoDe(dato.value);
                operador.replaceChildren.apply(operador, (campo ? OPERADORES[campo.tipo] : elegido ? [elegido] : []).map(function (o) { return opcion(o, TEXTO[o] || o); }));
                if (elegido) operador.value = elegido;
                operador.hidden = !operador.options.length;
            }

            function ofrecerValor(previo) {
                valor.replaceChildren();
                valor.hidden = operador.hidden || SIN_VALOR.indexOf(operador.value) >= 0;
                if (valor.hidden) return;
                var campo = campoDe(dato.value) || {};
                var varios = operador.value === 'en' || operador.value === 'noEn';
                var previos = previo == null ? [] : [].concat(previo).map(String);
                var opciones = (campo.valores || []).slice();
                if (opciones.length) {
                    // Un valor guardado que ya no está en la lista se conserva a la vista.
                    previos.forEach(function (p) {
                        if (!opciones.some(function (o) { return o.valor === p; })) opciones.push({ valor: p, texto: p });
                    });
                }
                if (opciones.length && varios) {
                    valor.append.apply(valor, opciones.map(function (o) {
                        return crear('label', { className: 'erp-opcion' }, [
                            crear('input', { type: 'checkbox', value: o.valor, checked: previos.indexOf(o.valor) >= 0 }), o.texto]);
                    }));
                    valor.setAttribute('role', 'group');
                    valor.setAttribute('aria-label', 'Valores');
                    return;
                }
                valor.removeAttribute('role');
                valor.removeAttribute('aria-label');
                var control;
                if (opciones.length) {
                    control = crear('select', { className: 'select-erp' }, opciones.map(function (o) { return opcion(o.valor, o.texto); }));
                    if (previos.length) control.value = previos[0];
                } else {
                    control = crear('input', { className: 'input-erp', type: varios ? 'text' : { 2: 'number', 4: 'date' }[campo.tipo] || 'text' });
                    if (control.type === 'number') control.step = 'any';
                    if (varios) control.placeholder = 'Separados por comas';
                    control.value = previos.join(', ');
                }
                control.required = true;
                control.setAttribute('aria-label', varios ? 'Valores, separados por comas' : 'Valor');
                valor.append(control);
            }

            fila.leer = function () {
                if (fila.guardada) return fila.guardada;
                var hoja = { campo: dato.value, operador: operador.value };
                if (SIN_VALOR.indexOf(operador.value) >= 0) return hoja;
                var casillas = $$('input[type="checkbox"]', valor);
                var varios = operador.value === 'en' || operador.value === 'noEn';
                if (casillas.length) hoja.valor = casillas.filter(function (c) { return c.checked; }).map(function (c) { return c.value; });
                else if (varios) hoja.valor = separar(valor.firstElementChild.value);
                else hoja.valor = valor.firstElementChild ? valor.firstElementChild.value.trim() : '';
                return hoja;
            };

            dato.addEventListener('change', function () { ofrecerOperadores(); ofrecerValor(); });
            operador.addEventListener('change', function () { ofrecerValor(); });
            // En captura: la fila deja de ser «la guardada» antes de que se escriba el JSON.
            li.addEventListener('input', function () { fila.guardada = null; }, true);
            li.addEventListener('change', function () { fila.guardada = null; }, true);
            li.addEventListener('input', escribir);
            li.addEventListener('change', escribir);
            quitar.addEventListener('click', function () {
                filas.splice(filas.indexOf(fila), 1);
                li.remove();
                escribir();
                $('doc-cond-add').focus();
            });

            fila.ofrecerDatos();
            ofrecerOperadores(guardada && guardada.operador);
            ofrecerValor(guardada && guardada.valor);
            filas.push(fila);
            lista.append(li);
            return fila;
        }

        // Una condición sobre un dato que no existe en ese momento queda fuera (y vuelve si se vuelve a elegir el momento).
        function pintar() {
            var fuera = [];
            filas.forEach(function (f) {
                f.li.hidden = !sirve(campoDe(f.dato.value));
                $$('select, input', f.li).forEach(function (c) { c.disabled = f.li.hidden; });
                if (f.li.hidden) fuera.push(campoDe(f.dato.value).nombre);
                f.quitar.setAttribute('aria-label', 'Quitar la condición' + (f.dato.value ? ' de ' + f.dato.selectedOptions[0].textContent : ''));
            });
            var visibles = filas.length - fuera.length;
            $('doc-cond-union').hidden = visibles < 2;
            $('doc-cond-vacia').hidden = visibles > 0;
            decir(aviso, fuera.length ? 'En ese momento no existe ' + fuera.join(', ') + ': esa condición se quita al guardar.' : '');
        }

        function escribir() {
            pintar();
            var vigentes = filas.filter(function (f) { return !f.li.hidden; });
            var igual = vigentes.length === guardadas.length && union.value === unionGuardada
                && vigentes.every(function (f, i) { return f.guardada && f.guardada === guardadas[i]; });
            var texto = igual ? original
                : vigentes.length ? JSON.stringify({ op: union.value, condiciones: vigentes.map(function (f) { return f.leer(); }) }) : '';
            if (json.value === texto) return;
            json.value = texto;
            avisarCambio(json);
        }

        var original = '';
        var guardadas = [];
        function cargar() {
            original = json.value;
            var leido = null;
            try { leido = original.trim() ? JSON.parse(original) : { op: 'todas', condiciones: [] }; } catch (e) { leido = null; }
            if (leido && leido.campo) leido = { op: 'todas', condiciones: [leido] };
            var simple = !!leido && Array.isArray(leido.condiciones) && leido.condiciones.every(function (c) { return c && c.campo; });
            filas = [];
            lista.replaceChildren();
            guardadas = simple ? leido.condiciones : [];
            unionGuardada = simple && leido.op || 'todas';
            union.value = unionGuardada;
            $('doc-cond-builder').hidden = !simple;
            $('doc-cond-avanzada').hidden = simple;
            crudo.value = original;
            if (!simple) return;
            guardadas.forEach(nuevaFila);
            pintar();
        }

        $('doc-cond-add').addEventListener('click', function () { nuevaFila().dato.focus(); pintar(); });
        union.addEventListener('change', escribir);
        evento.addEventListener('change', function () {
            if ($('doc-cond-builder').hidden) return;
            filas.forEach(function (f) { f.ofrecerDatos(); });
            escribir();
        });
        crudo.addEventListener('input', function () { json.value = crudo.value; });
        alRestablecer(cargar);
        cargar();
    }

    // ── Paquete ──
    function iniciarPaquete() {
        var lista = pagina.querySelector('[data-doc-filas]');
        var molde = pagina.querySelector('[data-doc-molde]');
        var orden = pagina.querySelector('[data-doc-orden]');
        var estado = pagina.querySelector('[data-doc-paquete-estado]');
        var guardadas = Array.from(lista.children).map(function (li) { return li.cloneNode(true); });

        function pintar() {
            var filas = Array.from(lista.children);
            filas.forEach(function (li, i) {
                var select = li.querySelector('select');
                var nombre = select.value ? select.selectedOptions[0].textContent.trim() : 'documento ' + (i + 1);
                select.setAttribute('aria-label', 'Documento ' + (i + 1));
                li.querySelector('[data-doc-subir]').hidden = i === 0;
                li.querySelector('[data-doc-subir]').setAttribute('aria-label', 'Subir ' + nombre);
                li.querySelector('[data-doc-quitar]').hidden = filas.length === 1;
                li.querySelector('[data-doc-quitar]').setAttribute('aria-label', 'Quitar ' + nombre);
            });
            orden.value = filas.map(function (li) { return li.querySelector('select').value || '0'; }).join(',');
        }

        lista.addEventListener('change', pintar);
        lista.addEventListener('click', function (e) {
            var li = e.target.closest('[data-doc-fila]');
            if (e.target.closest('[data-doc-subir]')) {
                li.previousElementSibling.before(li);
                pintar();
                estado.textContent = 'Quedó en el lugar ' + (Array.from(lista.children).indexOf(li) + 1) + '.';
                var subir = li.querySelector('[data-doc-subir]');
                (subir.hidden ? li.querySelector('select') : subir).focus();
            } else if (e.target.closest('[data-doc-quitar]')) {
                li.remove();
                pintar();
                estado.textContent = 'Se quitó de la lista.';
                pagina.querySelector('[data-doc-agregar]').focus();
            } else {
                return;
            }
            avisarCambio(orden);
        });
        pagina.querySelector('[data-doc-agregar]').addEventListener('click', function () {
            lista.append(molde.content.firstElementChild.cloneNode(true));
            pintar();
            lista.lastElementChild.querySelector('select').focus();
            avisarCambio(orden);
        });
        alRestablecer(function () {
            lista.replaceChildren.apply(lista, guardadas.map(function (li) { return li.cloneNode(true); }));
            pintar();
            avisarCambio(orden);
        });
        pintar();
    }

    // ── Variables ──
    function iniciarVariables() {
        var buscar = pagina.querySelector('[data-doc-ref-buscar]');
        var estado = pagina.querySelector('[data-doc-ref-estado]');
        var ayuda = pagina.querySelector('[data-doc-ref-ayuda]');
        buscar.addEventListener('input', function () {
            var q = sinAcentos(buscar.value.trim());
            var hay = 0;
            $$('[data-doc-ref-grupo]').forEach(function (grupo) {
                var titulo = sinAcentos(grupo.querySelector('summary').firstChild.textContent);
                var enGrupo = 0;
                $$('[data-doc-ref-fila]', grupo).forEach(function (fila) {
                    fila.hidden = q !== '' && titulo.indexOf(q) < 0 && sinAcentos(fila.textContent).indexOf(q) < 0;
                    if (!fila.hidden) enGrupo++;
                });
                grupo.hidden = enGrupo === 0;
                grupo.open = q !== '' && enGrupo > 0;
                hay += enGrupo;
            });
            ayuda.hidden = q !== '';
            decir(estado, q === '' ? '' : hay === 0 ? 'Ningún dato coincide.' : hay === 1 ? '1 dato.' : hay + ' datos.');
        });
    }
}());
