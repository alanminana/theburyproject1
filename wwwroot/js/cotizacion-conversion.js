/*
 * Detalle de la cotización: diálogo «Pasar la cotización a venta» (Views/Cotizacion/Detalles_tw.cshtml).
 * Pide la vista previa al servidor, muestra qué cambió y qué hay que decidir, y convierte. Los importes y las reglas son del
 * servidor: acá solo se muestran.
 */
(function () {
    'use strict';

    const root = document.querySelector('[data-cotizacion-conversion]');
    if (!root) return;

    const { formatCurrency, formatUsd, show, hide } = window.TheBury;
    const porId = function (id) { return document.getElementById(id); };

    const urls = {
        preview: root.dataset.previewUrl,
        convertir: root.dataset.convertirUrl,
        clientes: root.dataset.clientesUrl || '/Cotizacion/BuscarClientes',
        ventaEdit: root.dataset.ventaEditUrl || '/Venta/Edit/'
    };

    const modal = porId('cotizacion-conversion-modal');
    const loading = porId('cotizacion-conversion-loading');
    const contenido = porId('cotizacion-conversion-contenido');
    const erroresPanel = porId('cotizacion-conversion-errores');
    const erroresTitulo = porId('cotizacion-conversion-errores-titulo');
    const erroresLista = porId('cotizacion-conversion-errores-lista');
    const errorGeneralPanel = porId('cotizacion-conversion-error-general');
    const errorGeneralTexto = porId('cotizacion-conversion-error-general-texto');
    const totalEl = porId('cotizacion-total-cotizado');
    const totalPesosEl = porId('cotizacion-total-cotizado-pesos');
    const sinCambios = porId('cotizacion-sin-cambios');
    const advertenciasPanel = porId('cotizacion-conversion-advertencias');
    const advertenciasLista = porId('cotizacion-conversion-advertencias-lista');
    const detallesPreviewPanel = porId('cotizacion-detalles-preview-panel');
    const clienteOverridePanel = porId('cotizacion-cliente-override-panel');
    const clienteBuscarInput = porId('cotizacion-override-cliente-buscar');
    const clienteDropdown = porId('cotizacion-override-clientes-dropdown');
    const clienteIdInput = porId('cotizacion-override-cliente-id');
    const clienteNombreEl = porId('cotizacion-override-cliente-nombre');
    const politicaPrecios = porId('cotizacion-precio-politica');
    const precioCotizadoRadio = porId('cotizacion-precio-cotizado');
    const confirmarAdvertenciasPanel = porId('cotizacion-confirmar-advertencias-panel');
    const checkAdvertencias = porId('cotizacion-check-advertencias');
    const falta = porId('cotizacion-conversion-falta');
    const btnAbrir = porId('cotizacion-btn-convertir');
    const btnCancelar = porId('cotizacion-modal-cancelar');
    const btnConfirmar = porId('cotizacion-btn-confirmar-conversion');
    const TEXTO_CONFIRMAR = btnConfirmar.textContent;

    let previewData = null;
    let previewSecuencia = 0;
    let convirtiendo = false;
    // Cotización del dólar con la que se mostraron los precios actuales (vacía en modo pesos).
    let referenciaVista = '';
    // Fase 4.9: la cotización del dólar que el servidor pidió reconfirmar.
    let cotizacionPactoReconfirmada = null;
    let clienteSearchTimer = null;
    let clienteSearchController = null;
    // B-9: el «Configurar…» que se dibujó debajo de los motivos, si hay uno.
    let configurarEl = null;

    function clearChildren(el) {
        while (el.firstChild) el.removeChild(el.firstChild);
    }

    function crear(etiqueta, clase, texto) {
        const el = document.createElement(etiqueta);
        if (clase) el.className = clase;
        if (texto != null) el.textContent = texto;
        return el;
    }

    function appendItems(lista, items) {
        clearChildren(lista);
        items.forEach(function (texto) {
            const li = document.createElement('li');
            li.textContent = texto;
            lista.appendChild(li);
        });
    }

    // ------------------------------------------------------------------ Diálogo
    function cerrarModal() {
        // Con una conversión en vuelo no se cierra: reabrir permitiría enviarla dos veces.
        if (convirtiendo || !modal.open) return;
        modal.close();
    }

    function alCerrar() {
        previewSecuencia++;
        resetModal();
        btnAbrir.focus(); // WebKit no enfoca el botón al hacer clic, así que no lo restaura solo.
    }

    function bloquearCierre(valor) {
        convirtiendo = valor;
        btnCancelar.disabled = valor;
        modal.toggleAttribute('aria-busy', valor);
    }

    function resetModal() {
        previewData = null;
        [loading, contenido, erroresPanel, errorGeneralPanel, totalPesosEl, sinCambios, advertenciasPanel, detallesPreviewPanel,
            clienteOverridePanel, clienteDropdown, clienteNombreEl, politicaPrecios, confirmarAdvertenciasPanel].forEach(hide);
        [erroresLista, advertenciasLista, detallesPreviewPanel].forEach(clearChildren);
        ponerConfigurar(null);
        clienteIdInput.value = '';
        clienteBuscarInput.value = '';
        checkAdvertencias.checked = false;
        precioCotizadoRadio.checked = true;
        btnConfirmar.textContent = TEXTO_CONFIRMAR;
        actualizarBotonConfirmar();
    }

    function actualizarBotonConfirmar() {
        const pendientes = [];
        if (previewData && previewData.convertible) {
            if (previewData.clienteFaltante && clienteIdInput.value === '') pendientes.push('elegir el cliente');
            if (previewData.advertencias.length > 0 && !checkAdvertencias.checked) pendientes.push('marcar que lo revisaste');
            btnConfirmar.disabled = pendientes.length > 0;
        } else {
            btnConfirmar.disabled = true;
        }
        falta.textContent = pendientes.length > 0 ? 'Falta ' + pendientes.join(' y ') + '.' : '';
    }

    // ------------------------------------------------------------------ Vista previa
    async function cargarPreview() {
        if (modal.open) return;
        const secuencia = ++previewSecuencia;
        modal.showModal(); // <dialog> nativo: atrapa el foco, deja inerte el resto y cierra con Esc.
        show(loading);

        try {
            const resp = await fetch(urls.preview, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' }
            });
            if (!resp.ok) throw new Error('HTTP ' + resp.status);

            const data = await resp.json();
            if (secuencia !== previewSecuencia) return; // el diálogo se cerró mientras se calculaba
            previewData = data;
            renderPreview(data);
        } catch (_) {
            if (secuencia !== previewSecuencia) return;
            hide(loading);
            show(errorGeneralPanel);
            errorGeneralTexto.textContent = 'No pudimos revisar los precios y los productos. Cerrá esta ventana y volvé a intentarlo.';
        }
    }

    // B-9: «Configurar…» ({ texto, url }) llega solo si el rechazo se arregla configurando algo (el dólar de hoy) y el usuario puede
    // hacerlo; va debajo de los motivos, en el mismo aviso. configurar-faltante.js valida la dirección y le suma la vuelta a esta pantalla.
    function ponerConfigurar(configurar) {
        if (configurarEl) configurarEl.remove();
        configurarEl = null;
        const enlace = window.TheBury.enlaceConfigurar ? window.TheBury.enlaceConfigurar(configurar) : null;
        if (!enlace) return;
        configurarEl = crear('p');
        configurarEl.appendChild(enlace);
        erroresLista.after(configurarEl);
    }

    function mostrarErrores(titulo, errores, configurar) {
        erroresTitulo.textContent = titulo;
        appendItems(erroresLista, errores);
        ponerConfigurar(configurar);
        show(erroresPanel);
    }

    function renderPreview(data) {
        referenciaVista = data.referenciaMonetaria || '';
        hide(loading);

        // Sin nada que decidir: solo el motivo.
        if (!data.convertible) {
            mostrarErrores('No se puede pasar a venta', data.errores, data.configurar);
            actualizarBotonConfirmar();
            return;
        }

        const enUsd = data.monedaComercial === 1 && data.totalPactadoUsd != null;
        const pesos = formatCurrency(data.totalACobrar != null ? data.totalACobrar : data.totalCotizado);
        totalEl.textContent = enUsd ? formatUsd(data.totalPactadoUsd) : pesos;
        if (enUsd) {
            totalPesosEl.textContent = 'En pesos: ' + pesos + ', con el dólar a ' + formatCurrency(data.cotizacionPresupuesto);
            show(totalPesosEl);
        }

        const cambiaron = data.detalles.filter(function (d) { return d.precioCambio; });
        if (data.advertencias.length > 0) {
            appendItems(advertenciasLista, data.advertencias);
            show(advertenciasPanel);
            show(confirmarAdvertenciasPanel);
            renderDetalles(data.detalles, cambiaron, data.monedaComercial === 1);
        } else {
            show(sinCambios);
        }
        // Si ningún precio cambió, los dos precios son el mismo: no hay nada que elegir.
        if (cambiaron.length > 0) show(politicaPrecios);
        if (data.clienteFaltante) show(clienteOverridePanel);

        show(contenido);
        actualizarBotonConfirmar();
    }

    // Fase 4.9: en un presupuesto en dólares los importes son US$ (el contrato); los pesos dependen de la cotización.
    function renderDetalles(detalles, cambiaron, enUsd) {
        clearChildren(detallesPreviewPanel);
        const campo = function (d, nombre) { return enUsd ? d[nombre + 'Usd'] : d[nombre]; };
        const importe = function (valor) { return valor == null ? 'No disponible' : enUsd ? formatUsd(valor) : formatCurrency(valor); };
        const diferencia = function (valor) {
            return valor == null ? '—' : (valor > 0 ? '+ ' : valor < 0 ? '− ' : '') + importe(Math.abs(valor));
        };

        if (cambiaron.length > 0) {
            const table = crear('table', 'erp-tabla cotizacion-conversion__precios');
            const encabezado = table.createTHead().insertRow();
            ['Producto', 'Cotizado', 'Hoy', 'Diferencia'].forEach(function (titulo, i) {
                const th = crear('th', i > 0 ? 'erp-tabla__num' : '', titulo);
                th.scope = 'col';
                encabezado.appendChild(th);
            });
            const tbody = table.createTBody();
            cambiaron.forEach(function (d) {
                const tr = tbody.insertRow();
                const nombre = crear('th', '', d.nombreProducto);
                nombre.scope = 'row';
                if (d.cantidad !== 1) nombre.appendChild(crear('span', 'venta-detalle__dato', d.cantidad + ' unidades'));
                tr.appendChild(nombre);
                [importe(campo(d, 'precioCotizado')), importe(campo(d, 'precioActual')), diferencia(campo(d, 'diferenciaTotal'))].forEach(function (texto) {
                    tr.appendChild(crear('td', 'erp-tabla__num', texto));
                });
                if (d.cantidad !== 1) {
                    tr.lastChild.appendChild(crear('span', 'venta-detalle__dato', diferencia(campo(d, 'diferenciaUnitaria')) + ' cada una'));
                }
            });
            detallesPreviewPanel.appendChild(table);
            if (cambiaron.length < detalles.length) {
                detallesPreviewPanel.appendChild(crear('p', 'venta-detalle__dato', 'Los demás productos tienen el mismo precio.'));
            }
        } else if (enUsd) {
            detallesPreviewPanel.appendChild(crear('p', '', 'Los precios en dólares no cambiaron.'));
        }

        const sinUnidad = detalles.filter(function (d) { return d.requiereUnidadFisica; }).map(function (d) { return d.nombreProducto; });
        if (sinUnidad.length > 0) {
            detallesPreviewPanel.appendChild(crear('p', '', 'En la venta hay que elegir la unidad de: ' + sinUnidad.join(', ') + '.'));
        }
        if (detallesPreviewPanel.firstChild) show(detallesPreviewPanel);
    }

    // ------------------------------------------------------------------ Conversión
    async function confirmarConversion() {
        if (btnConfirmar.disabled || convirtiendo) return;

        bloquearCierre(true);
        btnConfirmar.disabled = true;
        btnConfirmar.textContent = 'Creando la venta…';
        hide(errorGeneralPanel);
        hide(erroresPanel);

        const request = {
            usarPrecioCotizado: precioCotizadoRadio.checked,
            referenciaVista: referenciaVista,
            confirmarAdvertencias: checkAdvertencias.checked,
            clienteIdOverride: clienteIdInput.value ? parseInt(clienteIdInput.value, 10) : null,
            observacionesAdicionales: null,
            // Fase 4.9: presupuesto en USD cuya cotización cambió: solo se envía después de que el servidor mostró la vigente.
            cotizacionPactoMostradaId: cotizacionPactoReconfirmada
        };

        let redirigiendo = false;
        try {
            const resp = await fetch(urls.convertir, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(request)
            });
            const data = await resp.json();

            if (resp.ok && data.exitoso) {
                redirigiendo = true;
                window.location.href = urls.ventaEdit + data.ventaId;
                return;
            }

            const errores = data.errores && data.errores.length > 0
                ? data.errores
                : [data.error || 'No se pudo crear la venta. Volvé a intentarlo.'];
            // Fase 4.9: la cotización del dólar cambió. El próximo «Pasar a venta» convierte con la vigente (reconfirmación explícita).
            const reconfirmar = Boolean(data.cotizacionDolarCambio && data.cotizacionVigenteId);
            if (reconfirmar) {
                cotizacionPactoReconfirmada = data.cotizacionVigenteId;
                errores.push('Si estás de acuerdo con el nuevo importe en pesos, volvé a tocar «Pasar a venta».');
            }
            mostrarErrores(reconfirmar ? 'Cambió el dólar: hace falta que confirmes' : 'No se puede pasar a venta', errores, data.configurar);
            erroresPanel.focus();
        } catch (_) {
            show(errorGeneralPanel);
            errorGeneralTexto.textContent = 'No pudimos comunicarnos con el servidor. Fijate la conexión y volvé a intentarlo.';
        } finally {
            if (!redirigiendo) {
                bloquearCierre(false);
                btnConfirmar.textContent = TEXTO_CONFIRMAR;
                actualizarBotonConfirmar();
            }
        }
    }

    // ------------------------------------------------------------------ Cliente de la venta (cotización sin cliente registrado)
    clienteBuscarInput.addEventListener('input', function () {
        clearTimeout(clienteSearchTimer);
        // Al escribir de nuevo, el que se había elegido deja de valer.
        clienteIdInput.value = '';
        hide(clienteNombreEl);
        actualizarBotonConfirmar();
        const term = this.value.trim();
        if (term.length < 2) {
            hide(clienteDropdown);
            return;
        }
        clienteSearchTimer = setTimeout(function () { buscarClientes(term); }, 280);
    });

    async function buscarClientes(term) {
        if (clienteSearchController) clienteSearchController.abort();
        clienteSearchController = new AbortController();
        try {
            const resp = await fetch(
                urls.clientes + '?term=' + encodeURIComponent(term) + '&take=10',
                { signal: clienteSearchController.signal }
            );
            if (!resp.ok) throw new Error('HTTP ' + resp.status);
            const items = await resp.json();
            if (items && items.length > 0) renderClientes(items);
            else avisarClientes('No encontramos clientes con «' + term + '».');
        } catch (err) {
            if (err.name !== 'AbortError') avisarClientes('No se pudo buscar. Probá de nuevo.');
        }
    }

    function avisarClientes(texto) {
        appendItems(clienteDropdown, [texto]);
        show(clienteDropdown);
    }

    function nombreCliente(c) {
        return c.display || (c.nombre + ' ' + (c.apellido || '')).trim();
    }

    function renderClientes(items) {
        clearChildren(clienteDropdown);
        items.forEach(function (c) {
            const opcion = crear('button', '', nombreCliente(c));
            opcion.type = 'button';
            opcion.addEventListener('click', function () { seleccionarCliente(c); });
            clienteDropdown.appendChild(document.createElement('li')).appendChild(opcion);
        });
        show(clienteDropdown);
    }

    function seleccionarCliente(c) {
        const nombre = nombreCliente(c);
        clienteIdInput.value = c.id;
        clienteBuscarInput.value = nombre;
        clienteNombreEl.textContent = 'Cliente elegido: ' + nombre;
        show(clienteNombreEl);
        hide(clienteDropdown);
        clienteBuscarInput.focus();
        actualizarBotonConfirmar();
    }

    document.addEventListener('click', function (e) {
        if (!clienteBuscarInput.contains(e.target) && !clienteDropdown.contains(e.target)) hide(clienteDropdown);
    });

    // ------------------------------------------------------------------ Eventos
    btnAbrir.addEventListener('click', cargarPreview);
    btnCancelar.addEventListener('click', cerrarModal);
    btnConfirmar.addEventListener('click', confirmarConversion);
    checkAdvertencias.addEventListener('change', actualizarBotonConfirmar);
    modal.addEventListener('close', alCerrar);
    modal.addEventListener('cancel', function (e) { if (convirtiendo) e.preventDefault(); });

    // Esc: primero cierra la lista de clientes; durante la conversión no cierra nada (Chromium ignora
    // preventDefault en «cancel» ante un segundo Esc, por eso también se frena la tecla).
    modal.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape') return;
        if (!clienteDropdown.classList.contains('hidden')) {
            e.preventDefault();
            hide(clienteDropdown);
            clienteBuscarInput.focus();
        } else if (convirtiendo) {
            e.preventDefault();
        }
    });

    // Volver con «atrás» (bfcache) después de convertir no debe dejar el diálogo bloqueado.
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        bloquearCierre(false);
        cerrarModal();
    });
})();
