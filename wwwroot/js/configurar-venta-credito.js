/**
 * configurar-venta-credito.js
 * Lógica de la vista ConfigurarVenta_tw de Crédito. No calcula saldo, recargo, total
 * financiado ni cuotas: eso es exclusivo del servidor (FinancialCalculationService vía
 * /Credito/SimularPlanVenta, server-authoritative con ventaId). Este script solo:
 *  - Cantidad de cuotas → si hay planes configurados, ajusta a la cantidad válida más
 *    cercana (dato, no cálculo: la lista de planes ya viene resuelta del servidor).
 *  - Dispara la simulación en tiempo real del plan (AJAX → /Credito/SimularPlanVenta,
 *    con ventaId) y pinta la respuesta tal cual, incluido el porcentaje aplicado.
 *  - Semáforo de evaluación preliminar.
 *
 * ML6: el método de cálculo y la fuente de configuración (Global/Manual/Cliente/Perfil/
 * Producto) ya no son elegibles acá — el porcentaje sale siempre del plan de cuotas
 * resuelto por el servidor. No hay ningún campo editable ni ningún dato local que decida
 * o precargue una tasa: el input de porcentaje es de solo lectura y se pinta con el valor
 * que devuelve la simulación del servidor.
 *
 * Se usa tanto en la página standalone (ConfigurarVenta_tw, auto-init sobre document)
 * como embebido dentro del wizard de Venta (venta-credito-embebido.js inyecta el
 * fragmento _ConfigurarVentaEmbebida y llama a initConfigurarVentaCredito(root, opts)
 * explícitamente). Por eso todas las búsquedas de nodos están scopeadas a `root` en vez
 * de a `document`: permite reinicializar sobre un fragmento reinyectado sin tocar ni
 * duplicar listeners de una instancia anterior (el fragmento viejo se descarta entero
 * vía innerHTML, así que sus listeners mueren con él).
 */
(function () {
    'use strict';

    function initConfigurarVentaCredito(root, opts) {
        root = root || document;
        opts = opts || {};
        const embebido = Boolean(opts.embedded);

        const creditoModule = window.TheBury && window.TheBury.CreditoModule;

        // ── DOM ────────────────────────────────────────────────────────────
        const $ = (sel) => root.querySelector(sel);

        const hdnMontoVenta    = $('#hdn-monto-venta');
        const hdnMontoFin      = $('#hdn-monto-financiado');
        const hdnVentaId       = $('#hdn-venta-id');
        const txtAnticipo      = $('#txt-anticipo');
        const txtMontoFin      = $('#txt-monto-financiado');

        const txtCuotas        = $('#txt-cuotas');
        // Read-only (ML6): pintado exclusivamente desde la respuesta del servidor, nunca
        // editable ni enviado en el POST (sin asp-for, sin atributo name).
        const txtTasa          = $('#txt-tasa');
        const txtGastos        = $('#txt-gastos');
        const txtFecha         = $('#txt-fecha-primera-cuota');

        const cuotasRangoInfo  = $('#cuotas-rango-info');
        const badgeTasaFuente  = $('#badge-tasa-fuente');
        const btnCancelar      = $('#btn-cancelar-credito');
        const btnGenerarContrato = $('#btn-generar-contrato');
        const btnConfirmar     = $('#btn-confirmar-credito');

        // Plan summary
        const planCuotaDetalle = $('#plan-cuota-detalle');
        const planCuotasLabel  = $('#plan-cuotas-label');
        const planCuotaEstimada = $('#plan-cuota-estimada');
        const planPrecioFinal  = $('#plan-precio-final');
        const planAnticipo     = $('#plan-anticipo');
        const planTasa         = $('#plan-tasa');
        const planInteres      = $('#plan-interes');
        const planCapital      = $('#plan-capital');
        const planGastos       = $('#plan-gastos');
        const planTotal        = $('#plan-total');
        const planFechaContainer = $('#plan-fecha-container');
        const planFechaPago    = $('#plan-fecha-pago');
        const planSimulando    = $('#plan-simulando');
        const planError        = $('#plan-error');
        // CSR-ML6: metadata del plan + tabla completa por cuota (vector autoritativo del servidor).
        const planCuotasSinRecargo = $('#plan-cuotas-sin-recargo');
        const planCuotasTablaBody  = $('#plan-cuotas-tabla-body');
        // CREDITO-VISUAL-02B: texto del <summary> de "Detalle por cuota" (details/summary
        // nativo, colapsado por defecto). El nodo <details> nunca se reemplaza acá — sólo
        // se actualiza este textContent y el tbody de la tabla (ver renderTablaCuotas) — así
        // que si el usuario ya lo abrió, una recalculación en vivo no lo vuelve a cerrar.
        const planCuotasDetalleSummary = $('[data-plan-cuotas-detalle-summary]');

        // VENTA-CREDITO-ARQUITECTURA-VISUAL-02: espejo de Revisión (Step 5) — mismos
        // valores que ya pinta el Resumen del plan de arriba, nunca un segundo cálculo ni
        // un segundo fetch (ver actualizarPlanResumen/actualizarSemaforo más abajo, únicos
        // puntos que escriben estos nodos). Sólo existen embebido en el wizard de Venta;
        // viven fuera de `root` (en #step-panel-revision), por eso se buscan sobre
        // `document`, no sobre `root` — la página standalone (embebido=false) no los tiene.
        const revTotal = embebido ? document.getElementById('rev-credito-total') : null;
        const revCuotaLabel = embebido ? document.getElementById('rev-credito-cuota-label') : null;
        const revCuota = embebido ? document.getElementById('rev-credito-cuota') : null;
        const revFecha = embebido ? document.getElementById('rev-credito-fecha') : null;
        const revPrecioFinal = embebido ? document.getElementById('rev-credito-precio-final') : null;
        const revAnticipo = embebido ? document.getElementById('rev-credito-anticipo') : null;
        const revSaldo = embebido ? document.getElementById('rev-credito-saldo') : null;
        const revTasa = embebido ? document.getElementById('rev-credito-tasa') : null;
        const revInteres = embebido ? document.getElementById('rev-credito-interes') : null;
        const revGastos = embebido ? document.getElementById('rev-credito-gastos') : null;
        const revCuotasSinRecargo = embebido ? document.getElementById('rev-credito-cuotas-sin-recargo') : null;

        const revSemaforoPanel = embebido ? document.getElementById('rev-semaforo-panel') : null;
        const revSemaforoDot = embebido ? document.getElementById('rev-semaforo-dot') : null;
        const revSemaforoBadge = embebido ? document.getElementById('rev-semaforo-badge') : null;
        const revSemaforoLabel = embebido ? document.getElementById('rev-semaforo-label') : null;
        const revSemaforoTag = embebido ? document.getElementById('rev-semaforo-tag') : null;
        const revSemaforoMensaje = embebido ? document.getElementById('rev-semaforo-mensaje') : null;
        const revSemaforoAlertas = embebido ? document.getElementById('rev-semaforo-alertas') : null;

        // VENTA-CREDITO-REDESIGN-VISUAL-IMPLEMENTACION-01: mismo patrón de espejo que
        // rev-semaforo-* arriba, pero hacia "Estado del crédito" (Views/Venta/_VentaWizardForm.cshtml,
        // fuera del fragmento embebido — por eso document.getElementById, no root-scoped). El
        // detalle completo (mensaje/alertas) sigue siendo exclusivo de "Configurar plan" (acá
        // mismo) y de Revisión; en Estado sólo se refleja el resumen de una línea ("Riesgo:
        // Alto · No bloquea").
        const estadoRiesgoRow = embebido ? document.getElementById('estado-riesgo-row') : null;
        const estadoRiesgoDot = embebido ? document.getElementById('estado-riesgo-dot') : null;
        const estadoRiesgoLabel = embebido ? document.getElementById('estado-riesgo-label') : null;
        const estadoRiesgoTag = embebido ? document.getElementById('estado-riesgo-tag') : null;

        // Semáforo
        const semaforoPanel    = $('#semaforo-panel');
        const semaforoVacio    = $('#semaforo-vacio');
        const semaforoBadge    = $('#semaforo-badge');
        const semaforoDot      = $('#semaforo-dot');
        const semaforoLabel    = $('#semaforo-label');
        const semaforoTag      = $('#semaforo-tag');
        const semaforoMensaje  = $('#semaforo-mensaje');
        const semaforoAlertas  = $('#semaforo-alertas');

        // ── Config from server ─────────────────────────────────────────────
        let clienteConfig = creditoModule && typeof creditoModule.parseJsonScript === 'function'
            ? creditoModule.parseJsonScript('[data-credito-json="cliente-config"]', {})
            : {};
        clienteConfig = clienteConfig || {};

        // ── Helpers ────────────────────────────────────────────────────────
        const formatCurrency = TheBury.formatCurrency;

        // ── Fase 4 (solo laboratorio): crédito referenciado en dólares ────────
        // Todo esto queda inerte si el servidor no dibujó el selector de moneda (compuerta cerrada o usuario sin rol).
        const radModalidad = Array.from(root.querySelectorAll('[data-modalidad-radio]'));
        const panelUsd = $('[data-usd-panel]');
        const chkAceptaUsd = $('[data-usd-acepta]');
        const hdnCotizacionId = $('[data-usd-cotizacion-id]');
        const avisoCambioUsd = $('[data-usd-cambio]');
        let usdActivo = false;
        let confirmarBloqueadoPorPlan = true;

        // Fase 4.9 (D49-P1): venta pactada en dólares. El anticipo se paga en pesos o en billetes; el servidor lo convierte una vez a la
        // cotización del pacto y devuelve el anticipo y el capital en US$ (este script no calcula importes).
        const panelPacto = $('[data-pacto-usd]');
        const radAnticipoMoneda = Array.from(root.querySelectorAll('[data-pacto-anticipo-moneda]'));
        const campoBillete = $('[data-pacto-billete-campo]');
        const txtAnticipoUsd = $('[data-pacto-billete]');
        // Etapa 2 (decisión 4, pagos mixtos): «MIX» = la parte en pesos del campo «Anticipo» más los billetes; el servidor suma y convierte.
        const hdnAnticipoMixto = $('[data-pacto-anticipo-mixto]');
        const filaAnticipoTotal = $('[data-pacto-anticipo-total]');
        function monedaAnticipo() { return radAnticipoMoneda.find((r) => r.checked)?.value || 'ARS'; }
        function anticipoEnBilletes() { return monedaAnticipo() === 'USD'; }
        function anticipoMixto() { return monedaAnticipo() === 'MIX'; }
        let monedaAnticipoPrevia = monedaAnticipo();
        function sincronizarAnticipoMoneda() {
            if (!panelPacto) return;
            const billetes = anticipoEnBilletes();
            const mixto = anticipoMixto();
            campoBillete?.classList.toggle('hidden', !(billetes || mixto));
            if (txtAnticipoUsd) txtAnticipoUsd.disabled = !(billetes || mixto);
            if (hdnAnticipoMixto) hdnAnticipoMixto.disabled = !mixto;
            filaAnticipoTotal?.classList.toggle('hidden', !mixto);
            panelPacto.querySelectorAll('[data-pacto-billete-ayuda]').forEach((p) => {
                p.classList.toggle('hidden', p.dataset.pactoBilleteAyuda !== (mixto ? 'MIX' : 'USD'));
            });
            // Con billetes solos el campo mostraba el equivalente calculado; en el mixto ese campo es la parte en pesos: se vuelve a cargar.
            if (mixto && monedaAnticipoPrevia === 'USD' && txtAnticipo) txtAnticipo.value = '';
            monedaAnticipoPrevia = monedaAnticipo();
            if (txtAnticipo) {
                txtAnticipo.readOnly = billetes;
                txtAnticipo.classList.toggle('cursor-not-allowed', billetes);
            }
        }
        function actualizarPanelPacto(data) {
            if (!panelPacto) return;
            const set = (sel, txt) => { const el = panelPacto.querySelector(sel); if (el) el.textContent = txt; };
            set('[data-pacto-anticipo-usd]', data.anticipoUsd != null ? formatUsd(data.anticipoUsd) : '—');
            set('[data-pacto-capital-usd]', data.capitalPactoUsd != null ? formatUsd(data.capitalPactoUsd) : '—');
            // En billetes, el anticipo en pesos es el equivalente que calculó el servidor (solo se muestra; el servidor lo recalcula al guardar).
            if (anticipoEnBilletes() && txtAnticipo && data.anticipo != null) txtAnticipo.value = Number(data.anticipo).toFixed(2);
            set('[data-pacto-anticipo-pesos]', anticipoMixto() && data.anticipo != null ? formatCurrency(data.anticipo) : '—');
        }

        function formatUsd(valor) {
            const n = Number(valor);
            if (!Number.isFinite(n)) return '-';
            // Espacio no separable: «US$» nunca queda en una línea y el número en otra (columnas angostas del detalle por cuota).
            return 'US$\u00a0' + n.toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
        }
        // Un solo punto decide la unidad de los importes del plan: dólares cuando el servidor respondió moneda = USD.
        function formatMonto(valor) { return usdActivo ? formatUsd(valor) : formatCurrency(valor); }

        function modalidadSeleccionada() {
            const marcado = radModalidad.find((r) => r.checked);
            return marcado ? marcado.value : 'PesosFijos';
        }
        function esDolaresSeleccionado() { return modalidadSeleccionada() === 'Dolares'; }

        function actualizarPanelDolares(data) {
            if (!panelUsd) return;
            const set = (sel, txt) => { const el = panelUsd.querySelector(sel); if (el) el.textContent = txt; };
            if (data.moneda !== 'USD') return;

            // La cotización que se le muestra al cliente es la de ESTA simulación; si cambió respecto de la que ya aceptó, hay que aceptar de nuevo.
            const anterior = hdnCotizacionId?.value;
            if (hdnCotizacionId && data.cotizacionId != null) {
                if (anterior && String(data.cotizacionId) !== anterior && chkAceptaUsd?.checked) {
                    chkAceptaUsd.checked = false;
                    avisarCambioCotizacion('La cotización del dólar cambió: ahora es ' + Number(data.cotizacion).toLocaleString('es-AR', { minimumFractionDigits: 4 }) + '. Mostrásela al cliente y pedile que acepte de nuevo.');
                }
                hdnCotizacionId.value = String(data.cotizacionId);
            }
            set('[data-usd-cotizacion]', '$ ' + Number(data.cotizacion).toLocaleString('es-AR', { minimumFractionDigits: 4 }));
            set('[data-usd-capital]', formatUsd(data.montoFinanciado));
            set('[data-usd-capital-pesos]', formatCurrency(data.montoFinanciadoPesos));
            set('[data-usd-cuota]', formatUsd(data.cuotas?.[0]?.total ?? data.cuotaEstimada));
            set('[data-usd-cuota-pesos]', formatCurrency(data.cuotaEstimadaEquivalentePesos));
            // 4.7: desglose antes de confirmar. Capital, interés y gastos por separado; el total incluye los gastos financiados.
            set('[data-usd-interes]', formatUsd(data.interesTotal));
            const gastosUsd = Number(data.gastosAdministrativos) || 0;
            const gastosPesos = Number(data.gastosAdministrativosDeclaradosPesos) || 0;
            set('[data-usd-gastos]', gastosPesos <= 0
                ? 'Sin gastos'
                : data.gastosFinanciados
                    ? formatUsd(gastosUsd) + ' (' + formatCurrency(gastosPesos) + ' a la cotización de origen, en las cuotas)'
                    : formatCurrency(gastosPesos) + ' declarados (no se financian)');
            set('[data-usd-total]', formatUsd(data.totalPlan ?? data.totalAPagar) + ' (≈ ' + formatCurrency(data.totalAPagarEquivalentePesos) + ' hoy)');
        }

        function avisarCambioCotizacion(mensaje) {
            if (!avisoCambioUsd) return;
            avisoCambioUsd.textContent = mensaje;
            avisoCambioUsd.classList.remove('hidden');
        }

        // Cierre 4.7: en dólares los gastos salen del plan (el servidor rechaza un importe del formulario); el campo en pesos queda en 0 y de solo lectura.
        const hintGastos = $('[data-gastos-hint]');
        const textoHintGastosPesos = hintGastos?.textContent ?? '';
        let gastosPesosGuardados = null;
        function sincronizarModalidad() {
            const dolares = esDolaresSeleccionado();
            panelUsd?.classList.toggle('hidden', !dolares);
            if (!dolares) usdActivo = false;
            if (txtGastos) {
                // Revisión de Codex (cierre 4.7): el importe en pesos se guarda al pasar a dólares y se restaura al volver; nunca se pierde sin edición del operador.
                if (dolares && !txtGastos.readOnly) {
                    gastosPesosGuardados = txtGastos.value;
                    txtGastos.value = '0';
                } else if (!dolares && txtGastos.readOnly && gastosPesosGuardados !== null) {
                    txtGastos.value = gastosPesosGuardados;
                    gastosPesosGuardados = null;
                }
                txtGastos.readOnly = dolares;
                txtGastos.classList.toggle('cursor-not-allowed', dolares);
            }
            if (hintGastos) hintGastos.textContent = dolares
                ? 'En dólares los gastos administrativos los define el plan de cuotas; se informan en el detalle en dólares.'
                : textoHintGastosPesos;
        }

        function show(el) { el?.classList.remove('hidden'); }
        function hide(el) { el?.classList.add('hidden'); }

        let simulacionTimer = null;
        // Pedido de simulación en vuelo: una simulación nueva (o una entrada que ya no se simula) lo cancela.
        let simulacionEnCurso = null;
        // Tiempo máximo de espera de /Credito/SimularPlanVenta: sin respuesta, el plan queda en error y no «Calculando…» para siempre.
        // data-simulacion-timeout-ms en el contenedor [data-credito-config] lo acorta (pruebas); por defecto 15 s.
        const timeoutConfigurado = Number(root.querySelector('[data-credito-config]')?.dataset.simulacionTimeoutMs);
        const SIMULACION_TIMEOUT_MS = timeoutConfigurado > 0 ? timeoutConfigurado : 15000;
        // Importes del resumen cuando no hay plan calculado: ni «Calculando…» ni «$ 0,00», que sugeriría un saldo calculado.
        const SIN_PLAN = '—';

        // CSR-ML6: números de cuota (1-based) marcados "sin recargo" en la metadata del plan
        // (data.cuotasSinRecargo), la misma autoridad que ya pinta #plan-cuotas-sin-recargo.
        // renderTablaCuotas la lee de acá en vez de recibirla por parámetro para no tocar su
        // firma (contrato congelado, ver CreditoPersonalCuotasTablaUiContractTests).
        let cuotasSinRecargoVigentes = [];

        function formatDateDisplay(dateStr) {
            if (!dateStr) return '-';
            const d = new Date(dateStr + 'T00:00:00');
            if (isNaN(d)) return dateStr;
            const meses = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio',
                'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'];
            return `${String(d.getDate()).padStart(2, '0')} de ${meses[d.getMonth()]}, ${d.getFullYear()}`;
        }

        // ── 1. Saldo a financiar ──────────────────────────────────────────
        // El saldo, el recargo y el total financiado los calcula exclusivamente el
        // servidor (FinancialCalculationService.SimularPlanCredito). Mientras se espera
        // la respuesta de /Credito/SimularPlanVenta se muestra un estado "calculando",
        // nunca un valor derivado en el navegador.
        function mostrarCalculando() {
            if (txtMontoFin) txtMontoFin.textContent = 'Calculando…';
        }

        // Cambio REAL del usuario (anticipo, cuotas, gastos, fecha): invalida lo ya confirmado.
        function marcarSimulacionPendiente() {
            mostrarCalculando();
            programarSimulacion();
        }

        txtAnticipo?.addEventListener('input', marcarSimulacionPendiente);

        // BUG reportado: la numeración de las secciones (1 Método, 2 Perfil, 3 Cuotas,
        // 4 Valores) está hardcodeada en el Razor. La sección 2 ("Perfil de crédito")
        // sólo se muestra cuando el método es "Usar perfil" — en cualquier otro caso
        // (el default, "Global") queda oculta y la numeración visible salta 1→3→4. Se
        // renumeran acá las secciones realmente visibles en cada cambio de método.
        function renumerarSecciones() {
            const visibles = Array.from(root.querySelectorAll('.sec-num'))
                .filter((num) => !num.closest('section')?.classList.contains('hidden'));
            visibles.forEach((num, index) => { num.textContent = String(index + 1); });
        }

        // ── 2. Planes de cuotas ────────────────────────────────────────────
        // ML6: único origen de "cuotas seleccionables". Cuando hay planes activos
        // configurados, las cantidades surgen de esos planes; el porcentaje de cada uno
        // es sólo informativo en el datalist (Razor) — nunca se copia acá a txtTasa, que
        // se pinta exclusivamente con la respuesta de /Credito/SimularPlanVenta.

        // La cantidad de cuotas es entera (el servidor rechaza otra cosa al confirmar). Lo que no lo es («9,5», o «9.» a medio
        // escribir, que el navegador informa como badInput) da NaN: no se trunca, no se acerca a un plan ni se simula. Vacío es 0.
        const MSG_CUOTAS_NO_ENTERAS = 'La cantidad de cuotas debe ser un número entero.';
        function cuotasTecleadas() {
            if (!txtCuotas) return 0;
            if (txtCuotas.validity?.badInput) return Number.NaN;
            const texto = String(txtCuotas.value ?? '').trim();
            if (texto === '') return 0;
            const valor = Number(texto);
            return Number.isInteger(valor) ? valor : Number.NaN;
        }

        // El mensaje propio reemplaza al genérico del navegador (bloquea el envío nativo) y el aviso va en #plan-error, sin
        // moverle el foco al operador. aria-invalid lo pinta validation-motion.css; el aviso se lee con el campo mientras dure.
        function marcarCuotasNoEnteras(noEnteras) {
            if (!txtCuotas) return;
            txtCuotas.setCustomValidity(noEnteras ? MSG_CUOTAS_NO_ENTERAS : '');
            if (noEnteras) {
                txtCuotas.setAttribute('aria-invalid', 'true');
                if (planError) txtCuotas.setAttribute('aria-describedby', planError.id);
            } else if (txtCuotas.getAttribute('aria-invalid') === 'true') {
                txtCuotas.removeAttribute('aria-invalid');
                txtCuotas.removeAttribute('aria-describedby');
                if (planError?.textContent === MSG_CUOTAS_NO_ENTERAS) hide(planError);
            }
        }

        function cuotasHabilitadasGlobal() {
            const lista = Array.isArray(clienteConfig.cuotasHabilitadas) ? clienteConfig.cuotasHabilitadas : [];
            const maxProducto = parseInt(clienteConfig.maxCuotasCreditoProducto) || null;
            return lista
                .filter(c => !maxProducto || c.cantidadCuotas <= maxProducto)
                .sort((a, b) => a.cantidadCuotas - b.cantidadCuotas);
        }

        function aplicarCuotasHabilitadas() {
            const planes = cuotasHabilitadasGlobal();
            if (!planes.length) return false;

            const cantidades = planes.map(c => c.cantidadCuotas);
            txtCuotas.min = cantidades[0];
            txtCuotas.max = cantidades[cantidades.length - 1];
            cuotasRangoInfo.textContent = `Cuotas disponibles según planes configurados: ${cantidades.join(', ')}.`;

            ajustarCuotaAPlanHabilitado();
            return true;
        }

        // Ajusta la cantidad tipeada a la más cercana entre las cantidades habilitadas por
        // los planes (dato del servidor, no un cálculo): nunca toca txtTasa.
        function ajustarCuotaAPlanHabilitado() {
            const planes = cuotasHabilitadasGlobal();
            if (!planes.length) return;

            const cantidades = planes.map(c => c.cantidadCuotas);
            const actual = cuotasTecleadas();
            if (Number.isNaN(actual)) return; // lo no entero queda como se escribió, inválido y con aviso
            if (!cantidades.includes(actual)) {
                const cercana = cantidades.reduce((p, c) => Math.abs(c - actual) < Math.abs(p - actual) ? c : p);
                txtCuotas.value = cercana;
            }
        }

        // ── 3. Simulación de Plan (AJAX) ──────────────────────────────────
        // Cambio de entrada del usuario: avisa al host (onCambioPlan) para que invalide la
        // configuración ya confirmada y agenda una nueva simulación.
        function programarSimulacion() {
            opts.onCambioPlan?.();
            agendarSimulacion();
        }

        // Agenda la simulación SIN avisar un cambio de plan. La usa la inicialización: pintar
        // el fragmento recién inyectado no es una edición del usuario, y avisar `onCambioPlan`
        // ahí invalidaba (configurado:false) un crédito que el servidor acaba de renderizar como
        // ya configurado, lo que bloqueaba Revisión y expulsaba al operador de ese paso.
        function agendarSimulacion() {
            // Ningún cambio de entrada deja el botón de confirmar habilitado con un plan
            // desactualizado: se deshabilita apenas se agenda una nueva simulación.
            deshabilitarConfirmar(true);
            // La simulación en vuelo se calculó con los valores anteriores: se invalida ya, no al
            // vencer la espera, para que su respuesta no pinte el plan ni habilite Confirmar mientras tanto.
            simulacionToken++;
            cancelarSimulacionEnCurso();
            clearTimeout(simulacionTimer);
            simulacionTimer = setTimeout(simularPlan, 400);
        }

        // Token de la simulación en curso: si llega una respuesta tardía de una simulación
        // ya superada por una más nueva, se descarta (evita pintar un plan desactualizado).
        let simulacionToken = 0;

        async function simularPlan() {
            const totalVenta = parseFloat(hdnMontoVenta?.value) || 0;
            const billetes = anticipoEnBilletes();
            const anticipo = billetes ? 0 : (parseFloat(txtAnticipo?.value) || 0);
            const cuotas = cuotasTecleadas();
            const gastos = parseFloat(txtGastos?.value) || 0;
            const fecha = txtFecha?.value || '';
            const ventaId = hdnVentaId?.value || '';

            // Sin plan a la vista ni confirmación: sería el de otra cantidad que la que se ve. Una respuesta todavía en
            // vuelo de la cantidad anterior tampoco se pinta.
            if (Number.isNaN(cuotas)) {
                simulacionToken++;
                cancelarSimulacionEnCurso();
                resetPlanResumen();
                marcarCuotasNoEnteras(true);
                if (planError) {
                    planError.textContent = MSG_CUOTAS_NO_ENTERAS;
                    show(planError);
                }
                return;
            }
            marcarCuotasNoEnteras(false);

            if (totalVenta <= 0 || cuotas <= 0) {
                simulacionToken++;
                cancelarSimulacionEnCurso();
                resetPlanResumen();
                return;
            }

            const token = ++simulacionToken;
            cancelarSimulacionEnCurso();
            const propia = new AbortController();
            simulacionEnCurso = propia;
            hide(planError);
            show(planSimulando);
            deshabilitarConfirmar(true);

            try {
                const params = new URLSearchParams({
                    totalVenta: totalVenta.toString(),
                    anticipo: anticipo.toString(),
                    cuotas: cuotas.toString(),
                    gastosAdministrativos: gastos.toString(),
                    fechaPrimeraCuota: fecha
                });
                // Server-authoritative: con ventaId el backend ignora totalVenta y resuelve el
                // porcentaje/planes efectivos de los productos de la venta. ML6: no se envía
                // metodoCalculo/fuenteConfiguracion/tasaMensual — el porcentaje sale siempre del
                // plan de cuotas, nunca de un valor local (ver CreditoController.SimularPlanVenta).
                if (ventaId) params.set('ventaId', ventaId);
                if (esDolaresSeleccionado()) params.set('modalidad', 'Dolares');
                if (billetes || anticipoMixto()) params.set('anticipoBilleteUsd', (parseFloat(txtAnticipoUsd?.value) || 0).toString());
                if (anticipoMixto()) params.set('anticipoMixto', 'true');

                const resp = await fetch(`/Credito/SimularPlanVenta?${params}`, {
                    signal: AbortSignal.any([propia.signal, AbortSignal.timeout(SIMULACION_TIMEOUT_MS)])
                });
                if (token !== simulacionToken) return; // superada por una simulación más nueva

                if (!resp.ok) {
                    const body = await resp.json().catch(() => null);
                    if (token !== simulacionToken) return; // un error que llega tarde no pisa la simulación vigente
                    mostrarPlanNoDisponible();
                    mostrarErrorPlan(body?.error || 'No se pudo calcular el plan. Revisá los valores ingresados.');
                    return;
                }

                const data = await resp.json();
                if (token !== simulacionToken) return;
                actualizarPlanResumen(data, cuotas);
                actualizarPanelDolares(data);
                actualizarPanelPacto(data);
                actualizarSemaforo(data);
                deshabilitarConfirmar(false);

            } catch (error) {
                // Cancelada por una simulación más nueva: el token ya cambió y la vigente pinta su propio resultado.
                if (token !== simulacionToken) return;
                mostrarPlanNoDisponible();
                mostrarErrorPlan(error?.name === 'TimeoutError'
                    ? 'El cálculo del plan está tardando demasiado. Reintentá en unos segundos.'
                    : 'No se pudo contactar al servidor para calcular el plan. Reintentá.');
            } finally {
                if (token === simulacionToken) hide(planSimulando);
                if (simulacionEnCurso === propia) simulacionEnCurso = null;
            }
        }

        function cancelarSimulacionEnCurso() {
            simulacionEnCurso?.abort();
            simulacionEnCurso = null;
        }

        // Error de la simulación: no queda a la vista un plan calculado con otros valores ni el «Calculando…» del saldo.
        function mostrarPlanNoDisponible() {
            resetPlanResumen();
            for (const el of [txtMontoFin, planCuotasLabel, planCuotaEstimada, planTasa, planInteres, planPrecioFinal, planAnticipo, planCapital,
                planGastos, planTotal, revTotal, revCuota, revPrecioFinal, revAnticipo, revSaldo, revTasa, revInteres, revGastos]) {
                if (el) el.textContent = SIN_PLAN;
            }
        }

        function mostrarErrorPlan(mensaje) {
            if (!planError) return;
            planError.textContent = mensaje;
            show(planError);
            planError.focus();
            deshabilitarConfirmar(true);
        }

        function deshabilitarConfirmar(deshabilitado) {
            if (!btnConfirmar) return;
            // Sin planes compatibles el botón ya viene deshabilitado desde el servidor
            // (Model.SinPlanesCompatibles); no reactivarlo aunque la simulación se resuelva.
            confirmarBloqueadoPorPlan = deshabilitado;
            if (clienteConfig.sinPlanesCompatibles) return;
            const faltaAceptacion = esDolaresSeleccionado() && chkAceptaUsd && !chkAceptaUsd.checked;
            btnConfirmar.disabled = deshabilitado || faltaAceptacion;
        }

        // Formatea el vector de cuotas devuelto por el servidor (ML3) como resumen corto:
        // cuotas iguales → "N cuotas de $X"; con importes distintos (residuo de redondeo Y/O
        // cuotas sin recargo, CSR-ML6) → "Ver detalle por cuota" (la tabla completa, siempre
        // visible, es la fuente visual final — no se resume comparando sólo primera vs última:
        // ver #plan-cuotas-tabla).
        function formatearDetalleCuotas(cuotas, cantidad) {
            if (!Array.isArray(cuotas) || cuotas.length === 0) return `${cantidad} cuotas`;
            if (cuotas.length === 1) return `1 cuota de ${formatMonto(cuotas[0].total)}`;

            const primera = cuotas[0].total;
            const todasIguales = cuotas.every((c) => Math.abs(Number(c.total) - Number(primera)) < 0.005);

            return todasIguales
                ? `${cuotas.length} cuotas de ${formatMonto(primera)}`
                : 'Ver detalle por cuota';
        }

        // CSR-ML6: "N°, N°, …" a partir de la metadata del plan (data.cuotasSinRecargo), nunca
        // inferido de interes === 0 (con un plan 0% todas las cuotas tendrían interés 0 sin estar
        // necesariamente marcadas como "sin recargo").
        function formatearCuotasSinRecargo(lista) {
            if (!Array.isArray(lista) || lista.length === 0) return 'Ninguna';
            return lista.slice().sort((a, b) => a - b).join(', ');
        }

        // CREDITO-VISUAL-02B, texto renombrado por VENTA-CREDITO-REDESIGN-VISUAL-
        // IMPLEMENTACION-01: texto corto del <summary> de "Ver desglose" (fusión de lo que
        // antes eran dos <details> separados, detalle financiero + detalle por cuota) —
        // misma cantidad de cuotas y mismo cuotaEstimada que ya pinta el Resumen del plan
        // (#plan-cuota-estimada), nunca un cálculo propio. Sin simulación válida todavía usa
        // un fallback neutral (nunca cero cuotas con importe cero, que sería engañoso).
        function formatearResumenDetalleCuotas(cantidad, cuotaEstimada) {
            if (!cantidad || cantidad <= 0 || !Number.isFinite(cuotaEstimada)) return 'Ver desglose ▸';
            const plural = cantidad === 1 ? 'cuota' : 'cuotas';
            return `${cantidad} ${plural} de ${formatMonto(cuotaEstimada)} · Ver desglose ▸`;
        }

        // Pinta la tabla completa por cuota tal cual el vector del servidor: no recalcula capital,
        // recargo ni total. VENTA-FORM-PAGO-CREDITO-02A: el badge "Sin recargo" se pintaba antes
        // por el propio interes de la fila (0), lo que contradecía #plan-cuotas-sin-recargo con
        // un plan 0% (todas las cuotas con interés 0 sin estar marcadas como "sin recargo" en la
        // metadata — exactamente el caso que formatearCuotasSinRecargo ya evita, ver su comentario
        // arriba). Ahora usa la misma metadata (cuotasSinRecargoVigentes) como única autoridad.
        // 4.6: en dólares la unidad se indica una sola vez en el título («Detalle por cuota · en US$») y las celdas llevan solo el número: con
        // «US$ » en cada celda la tabla angosta del resumen desbordaba a 1366-1440 px. En pesos queda exactamente como siempre.
        function celdaMonto(valor) {
            if (!usdActivo) return formatCurrency(valor);
            const n = Number(valor);
            return Number.isFinite(n) ? n.toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : '-';
        }
        function sincronizarEncabezadoMoneda() {
            const marca = root.querySelector('[data-plan-cuotas-moneda]');
            if (marca) marca.textContent = usdActivo ? ' · importes en US$' : '';
        }

        function renderTablaCuotas(cuotas) {
            if (!planCuotasTablaBody) return;
            planCuotasTablaBody.innerHTML = '';
            sincronizarEncabezadoMoneda();
            // 4.7: la columna de gastos solo aparece si el plan (en dólares) financia gastos.
            const conGastos = Array.isArray(cuotas) && cuotas.some((c) => Number(c.gastos) > 0);
            root.querySelectorAll('[data-col-gastos]').forEach((th) => th.classList.toggle('hidden', !conGastos));
            if (!Array.isArray(cuotas)) return;

            // P-3: en un contenedor angosto (resumen lateral, móvil) las columnas secundarias [data-col-sec] se ocultan
            // y su contenido pasa a una línea bajo el total (container query en credito-module.css). En ancho completo
            // esa línea no se muestra ni se lee: cada importe aparece una sola vez.
            const crearChipSinRecargo = () => {
                const badge = document.createElement('span');
                badge.className = 'chip chip-neutral';
                badge.textContent = 'Sin recargo';
                return badge;
            };

            cuotas.forEach((c) => {
                const sinRecargo = cuotasSinRecargoVigentes.includes(c.numeroCuota);
                const tr = document.createElement('tr');

                const tdNumero = document.createElement('td');
                tdNumero.textContent = c.numeroCuota;
                tr.appendChild(tdNumero);

                const tdCapital = document.createElement('td');
                tdCapital.className = 'num';
                tdCapital.style.textAlign = 'right';
                tdCapital.setAttribute('data-col-sec', '');
                tdCapital.textContent = celdaMonto(c.capital);
                tr.appendChild(tdCapital);

                const tdRecargo = document.createElement('td');
                tdRecargo.className = 'num';
                tdRecargo.style.textAlign = 'right';
                tdRecargo.setAttribute('data-col-sec', '');
                tdRecargo.textContent = celdaMonto(c.interes);
                if (sinRecargo) {
                    tdRecargo.appendChild(crearChipSinRecargo());
                }
                tr.appendChild(tdRecargo);

                if (conGastos) {
                    const tdGastos = document.createElement('td');
                    tdGastos.className = 'num';
                    tdGastos.style.textAlign = 'right';
                    tdGastos.setAttribute('data-col-sec', '');
                    tdGastos.textContent = celdaMonto(c.gastos ?? 0);
                    tr.appendChild(tdGastos);
                }

                const tdTotal = document.createElement('td');
                tdTotal.className = 'num';
                tdTotal.style.textAlign = 'right';
                tdTotal.style.fontWeight = '600';
                tdTotal.textContent = celdaMonto(c.total);

                // Los espacios entre partes no se ven (el desglose es flex) pero separan los importes al leerlos.
                const desglose = document.createElement('span');
                desglose.className = 'cuota-desglose';
                const agregarParte = (rotulo, valor) => {
                    const parte = document.createElement('span');
                    parte.textContent = `${rotulo} ${celdaMonto(valor)}`;
                    desglose.append(' ', parte);
                    return parte;
                };
                agregarParte('Capital', c.capital);
                const parteRecargo = agregarParte('Recargo', c.interes);
                if (sinRecargo) {
                    parteRecargo.append(' ', crearChipSinRecargo());
                }
                if (conGastos) {
                    agregarParte('Gastos', c.gastos ?? 0);
                }
                tdTotal.append(' ', desglose);
                tr.appendChild(tdTotal);

                planCuotasTablaBody.appendChild(tr);
            });
        }

        function actualizarPlanResumen(data, cuotas) {
            usdActivo = data.moneda === 'USD';
            // VENTA-CREDITO-REDESIGN-VISUAL-POLISH-01: el fragmento embebido retiró la fila
            // "Cantidad de cuotas" del resumen (redundante con el input de arriba y con "N
            // cuotas de $X ▸" del summary de "Ver desglose") — el nodo ya no existe ahí.
            // Guardado igual que el resto de los ids opcionales de esta función; la página
            // standalone (ConfigurarVenta_tw) sigue teniendo el nodo y sigue actualizándose
            // exactamente igual.
            if (planCuotasLabel) planCuotasLabel.textContent = cuotas;
            planCuotaEstimada.textContent = formatMonto(data.cuotaEstimada);
            // VENTA-CREDITO-REDESIGN-VISUAL-POLISH-01: en el fragmento embebido la etiqueta
            // "Cuota" queda siempre estática — la variante dinámica ("N cuotas de $X"/"Ver
            // detalle por cuota") duplicaba (y en el caso "Ver detalle por cuota", hasta
            // confundía como CTA no interactivo) lo que ya dice el <summary> "N cuotas de
            // $X · Ver desglose ▸" un par de líneas más abajo, ahora que ambos conviven en
            // la misma composición compacta. La página standalone (ConfigurarVenta_tw, sin
            // ese <summary> fusionado) conserva el comportamiento dinámico sin cambios.
            if (planCuotaDetalle && !embebido) planCuotaDetalle.textContent = formatearDetalleCuotas(data.cuotas, cuotas);
            planTasa.textContent = `${data.tasaAplicada?.toFixed(2) ?? '0'}%`;
            // ML6: única fuente del porcentaje mostrado en el form — nunca un valor local.
            if (txtTasa) txtTasa.value = (data.tasaAplicada ?? 0).toFixed(2);
            planInteres.textContent = formatMonto(data.interesTotal);
            if (planPrecioFinal) planPrecioFinal.textContent = formatCurrency(data.totalVenta ?? 0);
            if (planAnticipo) planAnticipo.textContent = formatCurrency(data.anticipo ?? 0);
            planCapital.textContent = formatMonto(data.montoFinanciado);
            if (txtMontoFin) txtMontoFin.textContent = formatMonto(data.montoFinanciado);
            if (hdnMontoFin) hdnMontoFin.value = (data.montoFinanciadoPesos ?? data.montoFinanciado ?? 0).toFixed(2);
            const gastosDeclaradosPesos = Number(data.gastosAdministrativosDeclaradosPesos) || 0;
            planGastos.textContent = usdActivo && !data.gastosFinanciados && gastosDeclaradosPesos > 0
                ? formatCurrency(gastosDeclaradosPesos) + ' (no se financian)'
                : formatMonto(data.gastosAdministrativos);
            // Total financiado = saldo a financiar + recargo (totalAPagar). Los gastos
            // administrativos son informativos aparte, nunca se suman a este total.
            planTotal.textContent = formatMonto(data.totalAPagar);
            // CSR-ML6: metadata del plan + tabla completa, pintadas tal cual las manda el servidor.
            // Misma lista para el resumen y para el badge por fila (renderTablaCuotas): una sola
            // autoridad, nunca pueden contradecirse.
            cuotasSinRecargoVigentes = Array.isArray(data.cuotasSinRecargo) ? data.cuotasSinRecargo : [];
            if (planCuotasSinRecargo) planCuotasSinRecargo.textContent = formatearCuotasSinRecargo(data.cuotasSinRecargo);
            renderTablaCuotas(data.cuotas);
            if (planCuotasDetalleSummary) planCuotasDetalleSummary.textContent = formatearResumenDetalleCuotas(cuotas, data.cuotaEstimada);

            if (data.fechaPrimerPago) {
                planFechaPago.textContent = formatDateDisplay(data.fechaPrimerPago);
                show(planFechaContainer);
            } else {
                hide(planFechaContainer);
            }

            // ML6.1: el badge junto al campo de porcentaje pinta data.fuentePorcentaje tal cual la
            // manda el servidor. Contrato congelado: el servidor siempre responde "Plan" (el plan
            // de cuotas es la única fuente del %) — nunca "Producto"/"Cliente"/"Manual"/"Global".
            if (badgeTasaFuente && data.fuentePorcentaje) {
                badgeTasaFuente.textContent = data.fuentePorcentaje;
                show(badgeTasaFuente);
            }

            // VENTA-CREDITO-ARQUITECTURA-VISUAL-02: espejo hacia Revisión, mismos valores
            // recién pintados arriba — ningún cálculo nuevo, sólo se copian a un segundo
            // nodo (mismo patrón que hero-*/data-rev-* en venta-page-wizard.js).
            if (revTotal) revTotal.textContent = formatMonto(data.totalAPagar);
            if (revCuotaLabel) revCuotaLabel.textContent = planCuotaDetalle ? planCuotaDetalle.textContent : 'Cuota';
            if (revCuota) revCuota.textContent = formatMonto(data.cuotaEstimada);
            if (revFecha) revFecha.textContent = data.fechaPrimerPago ? formatDateDisplay(data.fechaPrimerPago) : '-';
            if (revPrecioFinal) revPrecioFinal.textContent = formatCurrency(data.totalVenta ?? 0);
            if (revAnticipo) revAnticipo.textContent = formatCurrency(data.anticipo ?? 0);
            if (revSaldo) revSaldo.textContent = formatMonto(data.montoFinanciado);
            if (revTasa) revTasa.textContent = `${data.tasaAplicada?.toFixed(2) ?? '0'}%`;
            if (revInteres) revInteres.textContent = formatMonto(data.interesTotal);
            if (revGastos) revGastos.textContent = formatMonto(data.gastosAdministrativos);
            if (revCuotasSinRecargo) revCuotasSinRecargo.textContent = formatearCuotasSinRecargo(data.cuotasSinRecargo);
        }

        function resetPlanResumen() {
            if (planCuotasLabel) planCuotasLabel.textContent = '0';
            planCuotaEstimada.textContent = '$ 0,00';
            if (planCuotaDetalle) planCuotaDetalle.textContent = 'Cuota';
            planTasa.textContent = '0%';
            if (txtTasa) txtTasa.value = '';
            planInteres.textContent = '$ 0,00';
            if (planPrecioFinal) planPrecioFinal.textContent = '$ 0,00';
            if (planAnticipo) planAnticipo.textContent = '$ 0,00';
            planCapital.textContent = '$ 0,00';
            if (txtMontoFin) txtMontoFin.textContent = '$ 0,00';
            planGastos.textContent = '$ 0,00';
            planTotal.textContent = '$ 0,00';
            cuotasSinRecargoVigentes = [];
            if (planCuotasSinRecargo) planCuotasSinRecargo.textContent = 'Ninguna';
            if (planCuotasTablaBody) planCuotasTablaBody.innerHTML = '';
            if (planCuotasDetalleSummary) planCuotasDetalleSummary.textContent = 'Ver desglose ▸';
            hide(planFechaContainer);
            hide(planSimulando);
            hide(planError);
            deshabilitarConfirmar(true);

            if (revTotal) revTotal.textContent = '$ 0,00';
            if (revCuotaLabel) revCuotaLabel.textContent = 'Cuota';
            if (revCuota) revCuota.textContent = '$ 0,00';
            if (revFecha) revFecha.textContent = '-';
            if (revPrecioFinal) revPrecioFinal.textContent = '$ 0,00';
            if (revAnticipo) revAnticipo.textContent = '$ 0,00';
            if (revSaldo) revSaldo.textContent = '$ 0,00';
            if (revTasa) revTasa.textContent = '0%';
            if (revInteres) revInteres.textContent = '$ 0,00';
            if (revGastos) revGastos.textContent = '$ 0,00';
            if (revCuotasSinRecargo) revCuotasSinRecargo.textContent = 'Ninguna';
        }

        // ── 4. Semáforo de Evaluación ─────────────────────────────────────
        function actualizarSemaforo(data) {
            const estado = data.semaforoEstado;
            const mensaje = data.semaforoMensaje;

            if (!estado || estado === 'sinDatos') {
                hide(semaforoPanel);
                show(semaforoVacio);
                if (revSemaforoPanel) hide(revSemaforoPanel);
                if (estadoRiesgoRow) hide(estadoRiesgoRow);
                return;
            }

            hide(semaforoVacio);
            show(semaforoPanel);
            if (revSemaforoPanel) show(revSemaforoPanel);
            if (estadoRiesgoRow) show(estadoRiesgoRow);

            // VENTA-FORM-RIESGO-01: el semáforo es asesorio, no una decisión de
            // aprobación/rechazo (esa elegibilidad ya la resuelven los bloqueantes y el
            // cupo mostrados más arriba). "tag" ya no usa lenguaje de aprobación/rechazo
            // ("Aprobado"/"A revisar"/"Rechazado") para no contradecir visualmente que
            // "Confirmar crédito" sigue habilitado en Riesgo Alto: ver deshabilitarConfirmar,
            // que nunca depende de `estado`.
            //
            // CREDITO-VISUAL-02A: el contenedor (badgeClass) ya no lleva fondo/borde rojo/
            // amber/verde dominante — esa superficie competía visualmente con bloqueantes
            // reales (ej. "Cupo insuficiente — operación bloqueada"), haciendo que "Riesgo
            // alto" pareciera un rechazo. El color del nivel se conserva en el dot y en el
            // texto (labelClass/tagClass), que siguen distinguiendo bajo/moderado/alto; el
            // contenedor usa el mismo neutro en los tres niveles (mismo tono que el fallback
            // de "Otros motivos", ver mostrarMotivos en venta-create.js).
            const BADGE_NEUTRO = 'bg-slate-50 dark:bg-slate-800 border border-slate-200 dark:border-slate-700';
            const estados = {
                verde: {
                    dotClass: 'bg-green-500',
                    badgeClass: BADGE_NEUTRO,
                    labelClass: 'text-green-700 dark:text-green-400',
                    tagClass: 'text-green-600 dark:text-green-500',
                    label: 'Riesgo bajo',
                    tag: 'No bloquea'
                },
                amarillo: {
                    dotClass: 'bg-yellow-500',
                    badgeClass: BADGE_NEUTRO,
                    labelClass: 'text-yellow-700 dark:text-yellow-400',
                    tagClass: 'text-yellow-600 dark:text-yellow-500',
                    label: 'Riesgo moderado',
                    tag: 'No bloquea'
                },
                rojo: {
                    dotClass: 'bg-red-500',
                    badgeClass: BADGE_NEUTRO,
                    labelClass: 'text-red-700 dark:text-red-400',
                    tagClass: 'text-red-700 dark:text-red-400',
                    label: 'Riesgo alto',
                    tag: 'No bloquea'
                }
            };

            const config = estados[estado] || estados.amarillo;

            // VENTA-CREDITO-REDESIGN-VISUAL-IMPLEMENTACION-01: la card "Evaluación
            // preliminar" (badge + <details>Ver evaluación▸ con mensaje/alertas) se eliminó
            // del fragmento embebido — el resumen de una línea vive ahora en "Estado del
            // crédito" (ver estadoRiesgo* más abajo); mensaje/alertas completos siguen sólo
            // en Revisión y en la página standalone (ConfigurarVenta_tw, embebido=false, que
            // conserva su propia card íntegra y estos nodos siempre existen ahí). Guards acá
            // para que el standalone siga funcionando exactamente igual y para que el
            // embebido no rompa si algún día tampoco trae estos nodos.
            if (semaforoDot) semaforoDot.className = `size-4 rounded-full animate-pulse ${config.dotClass}`;
            if (semaforoBadge) semaforoBadge.className = `flex items-center justify-between p-3 rounded-lg ${config.badgeClass}`;
            if (semaforoLabel) {
                semaforoLabel.className = `font-bold ${config.labelClass}`;
                semaforoLabel.textContent = config.label;
            }
            if (semaforoTag) {
                semaforoTag.className = `text-[10px] uppercase font-black ${config.tagClass}`;
                semaforoTag.textContent = config.tag;
            }
            if (semaforoMensaje) semaforoMensaje.textContent = `"${mensaje}"`;

            // Alertas — armadas en una variable local (no directamente en semaforoAlertas,
            // que ya no existe en el fragmento embebido) para poder copiarlas tal cual a
            // los espejos de Revisión sin depender de que el nodo primario exista.
            let alertasHtml = '';
            if (data.mostrarMsgIngreso) {
                alertasHtml += `
                <div class="flex items-start gap-2 text-yellow-600 dark:text-yellow-500 text-sm">
                    <span class="material-symbols-outlined text-[18px]">warning</span>
                    <span>Verificar ingresos declarados del cliente.</span>
                </div>`;
            }
            if (data.mostrarMsgAntiguedad) {
                alertasHtml += `
                <div class="flex items-start gap-2 text-red-500 dark:text-red-400 text-sm">
                    <span class="material-symbols-outlined text-[18px]">error</span>
                    <span>Antigüedad laboral insuficiente.</span>
                </div>`;
            }
            if (semaforoAlertas) semaforoAlertas.innerHTML = alertasHtml;

            // VENTA-CREDITO-ARQUITECTURA-VISUAL-02: espejo hacia Revisión — mismo `config`
            // ya resuelto arriba (una sola vez) y mismo HTML de alertas ya armado, sólo se
            // copian a un segundo juego de nodos.
            if (revSemaforoDot) revSemaforoDot.className = `size-4 rounded-full ${config.dotClass}`;
            if (revSemaforoBadge) revSemaforoBadge.className = `flex items-center justify-between p-3 rounded-lg ${config.badgeClass}`;
            if (revSemaforoLabel) {
                revSemaforoLabel.className = `font-bold ${config.labelClass}`;
                revSemaforoLabel.textContent = config.label;
            }
            if (revSemaforoTag) {
                revSemaforoTag.className = `text-[10px] uppercase font-black ${config.tagClass}`;
                revSemaforoTag.textContent = config.tag;
            }
            if (revSemaforoMensaje) revSemaforoMensaje.textContent = `"${mensaje}"`;
            if (revSemaforoAlertas) revSemaforoAlertas.innerHTML = alertasHtml;

            // VENTA-CREDITO-REDESIGN-VISUAL-IMPLEMENTACION-01: espejo hacia "Estado del
            // crédito" — resumen de una línea ("Alto · No bloquea"), sin el prefijo "Riesgo"
            // de config.label porque la fila ya lo trae como <dt>.
            if (estadoRiesgoDot) estadoRiesgoDot.className = `size-4 rounded-full ${config.dotClass}`;
            if (estadoRiesgoLabel) {
                const nivel = config.label.replace(/^Riesgo\s+/i, '');
                estadoRiesgoLabel.className = `font-semibold ${config.labelClass}`;
                estadoRiesgoLabel.textContent = nivel.charAt(0).toUpperCase() + nivel.slice(1);
            }
            if (estadoRiesgoTag) {
                estadoRiesgoTag.className = `text-[10px] uppercase font-black ${config.tagClass}`;
                estadoRiesgoTag.textContent = config.tag;
            }
        }

        // ── 5. Event Listeners ────────────────────────────────────────────
        txtCuotas?.addEventListener('input', programarSimulacion);
        // Corregida a un entero, la marca y el aviso se van al escribirla (la simulación llega después).
        txtCuotas?.addEventListener('input', () => { if (!Number.isNaN(cuotasTecleadas())) marcarCuotasNoEnteras(false); });
        txtCuotas?.addEventListener('change', function () {
            ajustarCuotaAPlanHabilitado();
            programarSimulacion();
        });
        txtGastos?.addEventListener('input', programarSimulacion);
        radModalidad.forEach((r) => r.addEventListener('change', () => { sincronizarModalidad(); programarSimulacion(); }));
        chkAceptaUsd?.addEventListener('change', () => {
            avisoCambioUsd?.classList.add('hidden');
            deshabilitarConfirmar(confirmarBloqueadoPorPlan);
        });
        // El servidor rechazó la confirmación porque la cotización cambió: se vuelve a simular (trae la nueva) y se pide una nueva aceptación.
        root.addEventListener('credito:cotizacion-cambio', (ev) => {
            if (chkAceptaUsd) chkAceptaUsd.checked = false;
            if (hdnCotizacionId && ev.detail?.cotizacionVigenteId != null) hdnCotizacionId.value = String(ev.detail.cotizacionVigenteId);
            avisarCambioCotizacion(ev.detail?.message || 'La cotización del dólar cambió. Mostrásela al cliente y pedile que acepte de nuevo.');
            avisoCambioUsd?.focus();
            agendarSimulacion();
        });
        sincronizarModalidad();
        radAnticipoMoneda.forEach((r) => r.addEventListener('change', () => { sincronizarAnticipoMoneda(); marcarSimulacionPendiente(); }));
        txtAnticipoUsd?.addEventListener('input', marcarSimulacionPendiente);
        sincronizarAnticipoMoneda();
        txtFecha?.addEventListener('change', programarSimulacion);

        if (btnCancelar) {
            btnCancelar.addEventListener('click', function () {
                const cancelUrl = btnCancelar.getAttribute('data-credito-cancel-url') || '/Credito';
                const message = '¿Desea cancelar la configuración del crédito? Se perderán los cambios no guardados.';

                if (window.TheBury && typeof window.TheBury.confirmAction === 'function') {
                    window.TheBury.confirmAction(message, function () {
                        window.location.href = cancelUrl;
                    });
                } else {
                    window.location.href = cancelUrl;
                }
            });
        }

        // PROBLEMA 2 (doble request): este botón era antes un <button type="submit"
        // formaction=... formtarget="_blank" formnovalidate> — un submit nativo de página
        // completa SIN ningún guard (ni disabled, ni preventDefault). Un doble click (o una
        // respuesta lenta) abría dos pestañas nuevas y disparaba dos POST reales a
        // ContratoVentaCredito/Generar para la misma venta — la causa real del error
        // duplicado en el log. Ahora es type="button" e intercepta el click con fetch,
        // deshabilitando ANTES de cualquier await (mismo patrón ya usado y probado por
        // generarContratoEmbebido() en venta-credito-embebido.js para el fragmento embebido,
        // que nunca tuvo este problema). El backend además ya es idempotente ante una
        // carrera real (índice único de VentaId en ContratosVentaCredito, ver
        // ContratoVentaCreditoService.GenerarAsync).
        const contratoFeedback = $('#contrato-generar-feedback');

        if (btnGenerarContrato && !embebido) {
            btnGenerarContrato.addEventListener('click', async function () {
                if (btnGenerarContrato.disabled) return;
                btnGenerarContrato.disabled = true;
                const originalHtml = btnGenerarContrato.innerHTML;
                btnGenerarContrato.innerHTML = '<span class="material-symbols-outlined animate-spin">progress_activity</span> Generando contrato...';
                if (contratoFeedback) { contratoFeedback.textContent = ''; contratoFeedback.classList.add('hidden'); }

                const url = btnGenerarContrato.getAttribute('data-contrato-generar-url');
                const tokenInput = root.querySelector('input[name="__RequestVerificationToken"]');
                const params = new URLSearchParams();
                if (tokenInput) params.append('__RequestVerificationToken', tokenInput.value);

                try {
                    const resp = await fetch(url, {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
                        body: params.toString(),
                        credentials: 'same-origin'
                    });
                    const data = await resp.json().catch(() => null);
                    if (!resp.ok || !data || !data.success) {
                        throw new Error((data && data.message) || 'No se pudo generar el contrato.');
                    }

                    if (data.verUrl && typeof window.open === 'function') {
                        window.open(data.verUrl, '_blank', 'noopener');
                    }
                    // Recarga fresca: el servidor decide si el contrato quedó generado (mismo
                    // criterio que ya usa el fragmento embebido tras confirmarCreditoEmbebido/
                    // generarContratoEmbebido — nunca se asume nada del lado del navegador).
                    window.location.reload();
                } catch (error) {
                    btnGenerarContrato.disabled = false;
                    btnGenerarContrato.innerHTML = originalHtml;
                    if (contratoFeedback) {
                        contratoFeedback.textContent = error.message || 'No se pudo generar el contrato.';
                        contratoFeedback.classList.remove('hidden');
                    }
                }
            });
        }

        // ── 6. Primera cuota: cobro inmediato (F2, Micro-lote 6) ──────────
        // El cobro de la 1ª cuota al confirmar solo se ofrece cuando la primera cuota
        // vence HOY. La autoridad final es el servidor; esto es únicamente UX.
        const pcAplica       = $('[data-primera-cuota-aplica]');
        const pcNoAplica     = $('[data-primera-cuota-no-aplica]');
        const pcCobrar       = $('[data-primera-cuota-cobrar]');
        const pcMedioBox     = $('[data-primera-cuota-medio-container]');

        // «Hoy» y la fecha sugerida son los del día comercial argentino (fecha-defaults.js), no los del reloj del navegador.
        function hoyComercialIso() {
            const c = window.TheBury && typeof window.TheBury.ahoraComercial === 'function' ? window.TheBury.ahoraComercial() : null;
            if (c) return c.fecha;
            const hoy = new Date();
            return `${hoy.getFullYear()}-${String(hoy.getMonth() + 1).padStart(2, '0')}-${String(hoy.getDate()).padStart(2, '0')}`;
        }

        function fechaEsHoy(valor) {
            if (!valor) return false;
            return valor === hoyComercialIso();
        }

        function actualizarMedioVisibilidad() {
            if (pcCobrar && pcCobrar.checked) {
                show(pcMedioBox);
            } else {
                hide(pcMedioBox);
            }
        }

        function actualizarPrimeraCuota() {
            const venceHoy = fechaEsHoy(txtFecha?.value);
            if (venceHoy) {
                show(pcAplica);
                hide(pcNoAplica);
            } else {
                hide(pcAplica);
                show(pcNoAplica);
                // Fuera de "vence hoy" no puede quedar marcada la opción (el server también lo rechaza).
                if (pcCobrar) pcCobrar.checked = false;
            }
            actualizarMedioVisibilidad();
        }

        pcCobrar?.addEventListener('change', actualizarMedioVisibilidad);
        txtFecha?.addEventListener('change', actualizarPrimeraCuota);
        txtFecha?.addEventListener('input', actualizarPrimeraCuota);

        if (creditoModule && typeof creditoModule.initSharedUi === 'function') {
            creditoModule.initSharedUi();
        }

        // ── Init ──────────────────────────────────────────────────────────
        // Set default date if empty
        // Un mes después del día comercial de hoy. Antes salía de toISOString() (UTC): desde las 21:00 proponía un día de más.
        if (txtFecha && !txtFecha.value) {
            const [anio, mes, dia] = hoyComercialIso().split('-').map(Number);
            const d = new Date(Date.UTC(anio, mes, dia));
            txtFecha.value = d.toISOString().slice(0, 10);
        }

        // Si no hay cuotas definidas aún, usar 12 como valor inicial para mostrar la simulación. Un valor no entero (la
        // pantalla devuelta por el servidor con lo que se envió) no se reemplaza: la simulación inicial lo marca inválido.
        const cuotasIniciales = cuotasTecleadas();
        if (txtCuotas && !Number.isNaN(cuotasIniciales) && cuotasIniciales <= 0) {
            txtCuotas.value = 12;
        }

        // Initial state
        // ML6: no hay método/perfil que aplicar; sólo ajustar cuotas al plan habilitado
        // (dato del servidor) y numerar las secciones visibles (WIP: renumerarSecciones).
        aplicarCuotasHabilitadas();
        renumerarSecciones();
        mostrarCalculando();
        agendarSimulacion();
        actualizarPrimeraCuota();

        return {
            root,
            getBtnConfirmar: () => btnConfirmar,
            getBtnGenerarContrato: () => btnGenerarContrato
        };
    }

    window.TheBury = window.TheBury || {};
    window.TheBury.initConfigurarVentaCredito = initConfigurarVentaCredito;

    // Auto-init para la página standalone (ConfigurarVenta_tw). El fragmento embebido
    // en el wizard de Venta se inicializa explícitamente desde venta-credito-embebido.js
    // después de inyectar el HTML, así que no debe auto-ejecutarse acá.
    if (document.querySelector('[data-credito-config]') && !document.querySelector('[data-credito-config-embedded]')) {
        initConfigurarVentaCredito(document, { embedded: false });
    }
})();
