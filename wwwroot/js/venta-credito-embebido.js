/**
 * venta-credito-embebido.js
 * Cuotas del crédito personal dentro del paso «Forma de pago» de una venta. No calcula nada: usa /Credito/ConfigurarVenta
 * (embedded=true) y /ContratoVentaCredito/Generar, los mismos endpoints que la página ConfigurarVenta_tw (configurar-venta-credito.js
 * trabaja igual sobre el fragmento inyectado).
 *
 *  - Las cuotas se eligen sobre una venta guardada. Si todavía no hay crédito guardado, se pide con el botón «Elegir las cuotas»
 *    (/Venta/EditAjax o, en un alta, /Venta/CreateAjax): elegir la forma de pago en la lista, por sí solo, no guarda nada.
 *  - En un alta, desde ahí el formulario sigue como edición de esa misma venta, para que el envío final no cree otra.
 *  - Guardar las cuotas y generar el contrato van por fetch. El contrato se muestra en «Revisar y confirmar».
 *  - Emite venta:credito-validado {configurado:true} solo si el servidor dice que quedó configurado.
 */
(function () {
    'use strict';

    const ventaForm = document.getElementById('venta-form');
    const contenedor = document.getElementById('credito-embebido-contenedor');
    const cargandoEl = document.getElementById('credito-embebido-cargando');
    const errorBox = document.getElementById('credito-embebido-error');
    const pagoSelect = document.getElementById('select-tipo-pago');
    const btnElegir = document.getElementById('btn-elegir-cuotas');
    const panel = document.getElementById('panel-configuracion-credito');

    if (!ventaForm || !contenedor) return;

    const requiereCredito = () => window.VentaWizard?.requiereCredito?.()
        ?? pagoSelect?.value === pagoSelect?.dataset.creditoPersonalValue;
    const pasoActivo = () => window.VentaWizard?.pasoActivo?.();

    function show(el) { el?.classList.remove('hidden'); }
    function hide(el) { el?.classList.add('hidden'); }

    let ventaId = window.ventaInicial?.id || null;
    let creditoId = window.ventaInicial?.creditoId || null;
    let configurado = window.ventaInicial?.creditoConfigurado === true;
    let cargado = false;   // el fragmento inyectado refleja el estado vigente del servidor
    let enCurso = false;   // fetch de carga en curso (evita solicitudes superpuestas)
    // Hay cuotas para mostrar: la venta ya tenía su crédito guardado o se pidió con el botón.
    let solicitado = Boolean(ventaId && creditoId);
    // Aunque ventaId/creditoId ya existan (se guardó la venta al elegir las cuotas), un cambio posterior de cliente/productos/pago sólo vive en
    // el JS del wizard hasta el submit final: el total que lee el servidor sigue siendo
    // el viejo. Sin volver a sincronizar el borrador antes de recargar el fragmento, el
    // configurador mostraría un monto/plan desactualizado aunque "configurado" ya esté
    // correctamente en false.
    let debeResincronizarBorrador = false;

    function dispatchConfigurado(valor) {
        configurado = valor;
        document.dispatchEvent(new CustomEvent('venta:credito-validado', {
            detail: { configurado: valor, origenEmbebido: true }
        }));
    }

    // El mismo evento que venta-create.js dispara al invalidar elegibilidad ante cambios
    // de cliente/productos/pago (invalidarVerificacionCrediticia) también nos avisa a
    // nosotros: el fragmento cacheado quedó desactualizado (total/productos distintos) y
    // hay que recargarlo (con la venta vuelta a guardar) la próxima vez que se abra
    // Forma de pago. Se ignoran los eventos que originamos nosotros mismos (editar
    // anticipo/cuotas no invalida el fragmento en sí, sólo el "configurado").
    document.addEventListener('venta:credito-validado', (event) => {
        if (event.detail && event.detail.configurado === false && !event.detail.origenEmbebido) {
            cargado = false;
            configurado = false;
            if (ventaId && creditoId) debeResincronizarBorrador = true;
            // Si el paso ya está abierto (p. ej. se acaba de aplicar la excepción documental) no va a haber una «llegada» que lo recargue.
            cargarSiCorresponde();
        }
    });

    // Cambiar de forma de pago empieza de nuevo: volver a crédito personal pide otra vez las cuotas.
    pagoSelect?.addEventListener('change', () => {
        solicitado = false;
        contenedor.replaceChildren();
        ocultarError();
        actualizarBoton();
    });

    function actualizarBoton() {
        btnElegir?.classList.toggle('hidden', enCurso || contenedor.childElementCount > 0);
    }

    function cargarSiCorresponde() {
        if (solicitado && !cargado && requiereCredito() && ['pago', 'revisar'].includes(pasoActivo())) cargarConfigurador();
    }

    btnElegir?.addEventListener('click', async () => {
        solicitado = true;
        window.VentaWizard?.avisar?.('');
        await cargarConfigurador();
        // El botón pulsado desaparece: el foco sigue en las cuotas, o en el botón si no se pudieron traer.
        (cargado ? panel : btnElegir)?.focus();
    });

    // Modal "Completar datos del cliente" (cliente-datos-contractuales.js): una vez guardados, el
    // servidor vuelve a evaluar los faltantes al recargar el fragmento (nunca se asume nada acá).
    document.addEventListener('cliente:datos-contractuales-guardados', () => {
        cargado = false;
        cargarSiCorresponde();
    });

    // El guardado del borrador (EditAjax/CreateAjax, ver asegurarBorradorPersistido) puede
    // rechazar la venta con el mensaje de negocio crudo de ValidacionVentaResult.MensajeResumen
    // ("OPERACIÓN NO VIABLE: ... Requisitos pendientes: ..."), que ya está visible en detalle en
    // los paneles de arriba (documentación/cupo/mora/motivos, ver mostrarMotivos en
    // venta-create.js). Se reemplaza por un resumen corto que dirige ahí en vez de repetirlo.
    function mensajeControladoNoViable(detalle) {
        if (!detalle) return detalle;
        if (detalle.includes('OPERACIÓN NO VIABLE') || detalle.includes('Requisitos pendientes:')) {
            return 'El cliente no cumple los requisitos para crédito personal. Arriba está lo que falta.';
        }
        return detalle;
    }

    // B-9: `configurar` ({ texto, url }) llega del servidor solo si falta configurar algo y el usuario puede arreglarlo; el enlace
    // vuelve a esta venta (configurar-faltante.js). Sin él, el aviso queda como siempre.
    let ultimoError = null;   // { texto, configurar } del aviso visible, para volver a mostrarlo tras recargar el fragmento

    function mostrarError(mensaje, configurar) {
        if (!errorBox) return;
        const texto = mensajeControladoNoViable(mensaje);
        ultimoError = { texto, configurar };
        const volverA = ventaId ? `/Venta/Edit/${ventaId}` : undefined;
        if (window.TheBury?.mostrarConConfigurar) window.TheBury.mostrarConConfigurar(errorBox, texto, configurar, volverA);
        else errorBox.textContent = texto;
        show(errorBox);
        // El contrato se genera en «Revisar y confirmar», donde este aviso no se ve: va también sobre los botones.
        if (pasoActivo() === 'revisar') window.VentaWizard?.avisar?.(texto);
    }

    function ocultarError() {
        hide(errorBox);
        if (errorBox) errorBox.textContent = '';
        ultimoError = null;
    }

    // ── Persistir el borrador la primera vez que hace falta ────────────────
    // Dos casos posibles al llegar acá sin creditoId:
    //  - Crear: la venta ni siquiera existe todavía → /Venta/CreateAjax.
    //  - Editar: la venta ya existe (venía de antes, o recién se le cambió el medio de
    //    pago a Crédito Personal en este mismo edit) pero todavía no tiene crédito
    //    pendiente → /Venta/EditAjax/{id}, NUNCA CreateAjax (crearía una segunda venta).
    async function asegurarBorradorPersistido() {
        if (ventaId && creditoId && !debeResincronizarBorrador) return true;

        const formData = new FormData(ventaForm);
        const params = new URLSearchParams();
        for (const [key, value] of formData.entries()) {
            if (value instanceof File) continue;
            params.append(key, value);
        }

        const esActualizacion = Boolean(ventaId);
        const url = esActualizacion ? `/Venta/EditAjax/${ventaId}` : '/Venta/CreateAjax';

        let resp;
        try {
            resp = await fetch(url, {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: params.toString()
            });
        } catch {
            mostrarError('No se pudo guardar la venta: falló la conexión. Probá de nuevo.');
            return false;
        }

        const data = await resp.json().catch(() => null);

        // D-06: el borrador no se guardó porque cambiaron precios. Con la aceptación, se reintenta con la huella.
        if (data?.confirmacionImportes && window.TheBury?.confirmarImportes) {
            if (await window.TheBury.confirmarImportes(data.confirmacionImportes)) return asegurarBorradorPersistido();
            mostrarError('No se guardó nada: faltó aceptar los importes nuevos.');
            return false;
        }

        if (!data || !data.success || !data.creditoId) {
            const detalle = data?.errors ? Object.values(data.errors).flat().join(' ') : data?.message;
            mostrarError(detalle || 'No se pudo guardar la venta para elegir las cuotas.');
            return false;
        }

        ventaId = data.ventaId;
        creditoId = data.creditoId;
        ventaForm.dataset.creditoReservado = 'true';   // venta-page-wizard.js avisa que se libera si se vuelve a otra forma de pago

        if (!esActualizacion) {
            // Recién se creó: a partir de acá el wizard sigue como si estuviera editando
            // este borrador. El submit final ("Confirmar operación") debe actualizar la
            // misma venta, nunca crear una segunda (ver comentario de CreateAjax). El id
            // va explícito en la URL: a diferencia de un Edit real, acá no hay route value
            // ambiente ("/Venta/Create" no trae id) del que asp-action pudiera inferirlo.
            ventaForm.setAttribute('action', `/Venta/Edit/${ventaId}`);
            let hdnId = ventaForm.querySelector('input[name="Id"]');
            if (!hdnId) {
                hdnId = document.createElement('input');
                hdnId.type = 'hidden';
                hdnId.name = 'Id';
                ventaForm.appendChild(hdnId);
            }
            hdnId.value = String(ventaId);
        }

        const hdnRowVersion = ventaForm.querySelector('input[name="RowVersion"]');
        if (hdnRowVersion && data.rowVersion) {
            hdnRowVersion.value = data.rowVersion;
        }

        debeResincronizarBorrador = false;
        return true;
    }

    // ── Cargar / recargar el fragmento embebido ────────────────────────────
    async function cargarConfigurador() {
        if ((await cargarConfiguradorUnaVez(false)) === 'reintentar') {
            await cargarConfiguradorUnaVez(true);
        }
    }

    async function cargarConfiguradorUnaVez(esReintentoGuardando) {
        if (enCurso || !requiereCredito()) return;
        enCurso = true;
        ocultarError();
        show(cargandoEl);
        actualizarBoton();

        try {
            const ok = await asegurarBorradorPersistido();
            if (!ok) return;

            const params = new URLSearchParams({ id: String(creditoId), ventaId: String(ventaId), embedded: 'true' });
            const resp = await fetch(`/Credito/ConfigurarVenta?${params}`);

            if (!resp.ok) {
                const data = await resp.json().catch(() => null);
                // La venta figura autorizada pero hoy hay una razón nueva sin autorizar: se guarda el borrador una vez más
                // (EditAjax la devuelve a pendiente de autorización) y se recarga. Si sigue bloqueada, se muestra el motivo.
                if (data?.guardarVentaDeNuevo && !esReintentoGuardando) {
                    debeResincronizarBorrador = true;
                    return 'reintentar';
                }
                mostrarError(data?.message || 'No se pudieron traer las cuotas del crédito.', data?.configurar);
                cargado = false;
                return;
            }

            const html = await resp.text();
            contenedor.innerHTML = html;

            // El fragmento vive dentro de #venta-form (para compartir layout con el paso
            // Crédito), pero sus campos (CreditoId, ClienteId, Anticipo, el propio
            // __RequestVerificationToken, ...) NO deben viajar en el submit real del
            // wizard: varios nombres colisionan con propiedades de VentaViewModel
            // (ej. "ClienteId") y duplicar el antiforgery token rompe esa validación.
            // El atributo form="" apuntando a un id inexistente desasocia cada campo de
            // cualquier <form> ancestro sin afectar en nada su lectura/escritura por JS
            // (nosotros los leemos y posteamos por fetch, nunca por submit nativo).
            contenedor.querySelectorAll('input, select, textarea').forEach((el) => {
                el.setAttribute('form', 'credito-embebido-sin-form');
            });

            // Confirmar el crédito y generar el contrato modifican la venta server-side
            // (bumpean su RowVersion). Sin esto, el RowVersion sembrado al cargar la
            // página queda desactualizado y el submit final del wizard rebota con "La
            // venta fue modificada por otro usuario" — un 409 de concurrencia legítimo
            // por diseño, pero falso en este caso: el "otro usuario" es este mismo
            // configurador.
            const rowVersionActual = contenedor.querySelector('#hdn-venta-row-version')?.value;
            const hdnRowVersion = ventaForm.querySelector('input[name="RowVersion"]');
            if (rowVersionActual && hdnRowVersion) {
                hdnRowVersion.value = rowVersionActual;
            } else if (!rowVersionActual) {
                console.warn('[venta-credito-embebido] El fragmento de ConfigurarVenta no trajo #hdn-venta-row-version: el RowVersion del wizard puede quedar desactualizado.');
            }

            window.TheBury.initConfigurarVentaCredito(contenedor, {
                embedded: true,
                onCambioPlan: () => { if (configurado) dispatchConfigurado(false); }
            });
            wireBotonesEmbebidos();
            moverContratoARevision();
            cargado = true;

            // Sincronizar "configurado" con lo que el servidor efectivamente refleja en
            // este fragmento recién renderizado, no con lo que asumíamos antes de pedirlo.
            const yaConfigurado = contenedor.querySelector('[data-credito-embebido-ya-configurado]') != null;
            if (yaConfigurado !== configurado) dispatchConfigurado(yaConfigurado);
        } catch {
            mostrarError('No se pudieron traer las cuotas: falló la conexión. Probá de nuevo.');
            cargado = false;
        } finally {
            enCurso = false;
            hide(cargandoEl);
            actualizarBoton();
        }
    }

    // ── El contrato se muestra en «Revisar y confirmar» ────────────────────
    // El fragmento trae la sección del contrato junto a las cuotas. Se mueve el mismo nodo, ya conectado por wireBotonesEmbebidos:
    // no se duplica. El destino se vacía antes porque cada recarga trae una sección nueva.
    function moverContratoARevision() {
        const seccionContrato = contenedor.querySelector('[data-credito-embebido-contrato-seccion]');
        const destino = document.getElementById('revision-credito-contrato-slot');
        if (!seccionContrato || !destino) return;
        destino.innerHTML = '';
        destino.appendChild(seccionContrato);
    }

    function wireBotonesEmbebidos() {
        const btnConfirmar = contenedor.querySelector('[data-credito-embebido-confirmar]');
        // Guarda por fetch, sin submit: input-rules.js frena el click si hay un importe ambiguo (anticipo, gastos, dólares).
        btnConfirmar?.setAttribute('data-exige-montos', '#credito-embebido-contenedor');
        const feedback = contenedor.querySelector('#credito-embebido-confirmar-feedback');
        // «Continuar» ya está siempre en el mismo lugar: el botón propio del fragmento sobra.
        contenedor.querySelector('[data-credito-embebido-continuar-revision]')?.setAttribute('hidden', '');

        btnConfirmar?.addEventListener('click', async () => {
            btnConfirmar.disabled = true;
            if (feedback) {
                feedback.textContent = 'Guardando las cuotas…';
                show(feedback);
            }
            ocultarError();

            const ok = await confirmarCreditoEmbebido();
            if (!ok) {
                btnConfirmar.disabled = false;
                if (feedback) hide(feedback);
                return;
            }

            // Recarga fresca: el servidor decide si el crédito quedó Configurado y si el
            // contrato ya puede generarse. No se asume nada del lado del navegador.
            await cargarConfigurador();
            panel?.focus();
        });

        const btnContrato = contenedor.querySelector('[data-credito-embebido-generar-contrato]');
        btnContrato?.addEventListener('click', async () => {
            if (btnContrato.disabled) return;

            // La pestaña se reserva ANTES del primer await, en el mismo gesto del click: un
            // window.open() disparado después de un await ya no cuenta como iniciado por el
            // usuario y los navegadores lo bloquean como popup. Si el navegador igual lo
            // bloquea acá (ventanaContrato === null), el flujo sigue sin tratarlo como error
            // — el fragmento recargado abajo ya trae el link manual "Ver / imprimir contrato".
            const ventanaContrato = abrirPestanaReservada();
            btnContrato.disabled = true;
            ocultarError();
            window.VentaWizard?.avisar?.('');

            const verUrl = await generarContratoEmbebido();
            if (verUrl) {
                navegarPestanaReservada(ventanaContrato, verUrl);
            } else {
                cerrarPestanaReservada(ventanaContrato);
            }

            // Recarga fresca: el servidor decide si el contrato quedó generado (o si sigue
            // faltando algún dato contractual) — nunca se asume nada del lado del navegador.
            const fallo = verUrl || !errorBox?.textContent ? null : ultimoError;
            await cargarConfigurador();
            if (fallo) mostrarError(fallo.texto, fallo.configurar);
            // El botón pulsado se reemplaza: el foco sigue en el contrato.
            document.querySelector('#revision-credito-contrato-slot :is(a, button)')?.focus();
        });
    }

    // Reservar/navegar/cerrar la pestaña del contrato en el gesto de click del usuario (ver
    // wireBotonesEmbebidos). about:blank en vez de la URL final porque todavía no la tenemos:
    // ese fetch es async y recién resuelve después de este mismo tick.
    function abrirPestanaReservada() {
        let ventana = null;
        try {
            ventana = window.open('about:blank', '_blank');
            if (ventana) ventana.opener = null;
        } catch {
            ventana = null;
        }
        return ventana;
    }

    function navegarPestanaReservada(ventana, url) {
        if (!ventana || ventana.closed) return;
        try {
            ventana.location.href = url;
        } catch {
            // El operador todavía puede abrir el contrato desde el link manual
            // "Ver / imprimir contrato" que trae el fragmento recargado.
        }
    }

    function cerrarPestanaReservada(ventana) {
        if (!ventana || ventana.closed) return;
        try {
            ventana.close();
        } catch {
            // A lo sumo queda una pestaña about:blank que el operador puede cerrar a mano.
        }
    }

    async function confirmarCreditoEmbebido() {
        const tokenInput = contenedor.querySelector('input[name="__RequestVerificationToken"]');
        const campos = [
            'CreditoId', 'VentaId', 'ClienteId', 'Monto', 'MontoFinanciado', 'FuenteConfiguracion',
            'MetodoCalculo', 'PerfilCreditoSeleccionadoId', 'CantidadCuotas', 'Anticipo', 'TasaMensual',
            'GastosAdministrativos', 'FechaPrimeraCuota', 'MedioPagoPrimeraCuota'
        ];
        const params = new URLSearchParams();
        campos.forEach((nombre) => {
            const el = contenedor.querySelector(`[name="${nombre}"]`);
            if (el) params.append(nombre, el.value ?? '');
        });
        // Fase 4: moneda elegida, aceptación expresa y cotización que se le mostró al cliente (el servidor revalida todo).
        const modalidad = contenedor.querySelector('input[name="Modalidad"]:checked') || contenedor.querySelector('input[type="hidden"][name="Modalidad"]');
        if (modalidad) params.append('Modalidad', modalidad.value);
        const aceptaDolares = contenedor.querySelector('[data-usd-acepta]');
        if (aceptaDolares) params.append('AceptaDolares', aceptaDolares.checked ? 'true' : 'false');
        const cotizacionAceptada = contenedor.querySelector('[data-usd-cotizacion-id]');
        if (cotizacionAceptada?.value) params.append('TipoCambioAceptadoId', cotizacionAceptada.value);
        // Fase 4.9 (D49-P1): venta pactada en dólares; cotización del pacto mostrada y, si el anticipo es en billetes, los dólares.
        const cotizacionPacto = contenedor.querySelector('[data-pacto-cotizacion-id]');
        if (cotizacionPacto?.value) params.append('CotizacionPactoMostradaId', cotizacionPacto.value);
        const anticipoBillete = contenedor.querySelector('[data-pacto-billete]');
        if (anticipoBillete && !anticipoBillete.disabled && anticipoBillete.value) params.append('AnticipoBilleteUsd', anticipoBillete.value);
        // Etapa 2 (decisión 4): anticipo mixto (parte en pesos más billetes).
        const anticipoMixto = contenedor.querySelector('[data-pacto-anticipo-mixto]');
        if (anticipoMixto && !anticipoMixto.disabled) params.append('AnticipoMixto', 'true');
        const chkCobrar = contenedor.querySelector('[data-primera-cuota-cobrar]');
        params.append('CobrarPrimeraCuota', chkCobrar?.checked ? 'true' : 'false');
        if (tokenInput) params.append('__RequestVerificationToken', tokenInput.value);
        params.append('embedded', 'true');

        try {
            const resp = await fetch('/Credito/ConfigurarVenta', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: params.toString()
            });
            const data = await resp.json().catch(() => null);
            if (data?.cotizacionCambio) {
                contenedor.dispatchEvent(new CustomEvent('credito:cotizacion-cambio', { detail: data }));
            }
            if (!resp.ok || !data?.success) {
                mostrarError(data?.message || (data?.errors && Object.values(data.errors).flat().join(' ')) || 'No se pudieron guardar las cuotas. Revisá los datos.',
                    data?.configurar);
                return false;
            }
            return true;
        } catch {
            mostrarError('No se pudieron guardar las cuotas: falló la conexión. Probá de nuevo.');
            return false;
        }
    }

    // Devuelve la verUrl del contrato (generado ahora o ya existente — Generar es idempotente
    // por VentaId, ver ContratoVentaCreditoService.GenerarAsync) para que el caller navegue la
    // pestaña ya reservada, o null si falló / faltan datos contractuales.
    async function generarContratoEmbebido() {
        const tokenInput = contenedor.querySelector('input[name="__RequestVerificationToken"]');
        const params = new URLSearchParams({ ventaId: String(ventaId) });
        if (tokenInput) params.append('__RequestVerificationToken', tokenInput.value);

        try {
            const resp = await fetch('/ContratoVentaCredito/Generar', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
                body: params.toString()
            });
            const data = await resp.json().catch(() => null);
            if (!resp.ok || !data?.success) {
                mostrarError(data?.message || 'No se pudo generar el contrato.', data?.configurar);
                return null;
            }
            return data.verUrl || null;
        } catch {
            mostrarError('No se pudo generar el contrato: falló la conexión. Probá de nuevo.');
            return null;
        }
    }

    // Al abrir Forma de pago se muestran las cuotas guardadas; en «Revisar» hacen falta para el resumen del crédito y el contrato.
    document.addEventListener('venta:wizard-paso-activo', cargarSiCorresponde);
    actualizarBoton();
})();
