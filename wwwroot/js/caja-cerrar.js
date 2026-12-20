document.addEventListener('DOMContentLoaded', () => {
    // Tolerancias por moneda (D-6), las mismas que aplica el servidor (CajaConstants).
    const formCierre = document.getElementById('form-cerrar');
    const TOLERANCIA = Number.parseFloat(formCierre?.dataset.toleranciaPesos) || 0.01;
    const TOLERANCIA_USD = Number.parseFloat(formCierre?.dataset.toleranciaDolares) || 0.01;
    const usd = TheBury.formatUsd;

    const inputs = document.querySelectorAll('.arqueo-input');
    const montoEsperadoEl = document.getElementById('monto-esperado');
    const totalRealEl = document.getElementById('total-real');
    const diferenciaValorEl = document.getElementById('diferencia-valor');
    const diferenciaIconEl = document.getElementById('diferencia-icon');
    const diferenciaStatusEl = document.getElementById('diferencia-status');
    const diferenciaHelpEl = document.getElementById('diferencia-help');
    const justificacionEl = document.getElementById('justificacion');
    const justificacionWrapEl = document.querySelector('[data-caja-justificacion]');

    const resultadoPesosEl = document.getElementById('result');
    const TONOS_RESULTADO = ['is-ok', 'is-warn', 'is-bad'];

    const montoEsperado = parseFloat(montoEsperadoEl?.dataset.value) || 0;

    // Importe con signo explícito, igual en las dos monedas: +sobrante, −faltante (por centavos: un resto de redondeo no lleva signo).
    function conSigno(valor, formato) {
        const centavos = Math.round(valor * 100);
        return `${centavos > 0 ? '+' : centavos < 0 ? '−' : ''}${formato(Math.abs(valor))}`;
    }

    // Diferencia en centavos, como la calcula el servidor (decimal): en coma flotante 99,99 − 100 da 0,0100000000000051, que superaba la
    // tolerancia de un centavo y pedía justificar un cierre que el servidor acepta (revisión de Codex de la tanda de dólares).
    function restarEnCentavos(contado, esperado) {
        return (Math.round(contado * 100) - Math.round(esperado * 100)) / 100;
    }

    // El chip es la región viva: dice la moneda al lector de pantalla (dos «Faltante» seguidos no dicen cuál es cuál).
    function escribirEstado(chip, texto, moneda) {
        const contexto = document.createElement('span');
        contexto.className = 'sr-only';
        contexto.textContent = ` en ${moneda}`;
        chip.replaceChildren(texto, contexto);
    }

    function setStatus({ label, help, tone, icon, resultado }) {
        if (diferenciaStatusEl) {
            escribirEstado(diferenciaStatusEl, label, 'pesos');
            diferenciaStatusEl.className = `chip ${tone.badge}`;
            diferenciaStatusEl.style.visibility = 'visible';
        }

        if (diferenciaHelpEl) {
            diferenciaHelpEl.textContent = help;
        }

        if (diferenciaIconEl) {
            diferenciaIconEl.textContent = icon;
            diferenciaIconEl.classList.remove('text-emerald-500', 'text-rose-500', 'text-amber-500');
            diferenciaIconEl.classList.add(tone.icon);
        }

        resultadoPesosEl?.classList.remove(...TONOS_RESULTADO);
        resultadoPesosEl?.classList.add(resultado);

        if (justificacionWrapEl) {
            justificacionWrapEl.className = `rounded-2xl border p-5 shadow-sm ${tone.panel}`;
        }
    }

    let diferenciaActual = 0;
    let cierreConfirmado = false;

    function recalcular() {
        // Sin monto ingresado no hay diferencia que informar: estado neutro (no "faltante total").
        if ([...inputs].every(input => input.value.trim() === '')) {
            totalRealEl.textContent = TheBury.formatCurrency(0);
            diferenciaValorEl.textContent = '—';
            resultadoPesosEl?.classList.remove(...TONOS_RESULTADO);
            if (diferenciaStatusEl) {
                diferenciaStatusEl.style.visibility = 'hidden';
            }
            if (diferenciaHelpEl) {
                diferenciaHelpEl.textContent = 'Ingresá el efectivo contado para ver la diferencia.';
            }
            justificacionEl.disabled = true;
            justificacionEl.value = '';
            justificacionWrapEl?.classList.add('hidden');
            return;
        }

        let totalReal = 0;
        inputs.forEach(input => {
            totalReal += parseFloat(input.value) || 0;
        });

        const diferencia = restarEnCentavos(totalReal, montoEsperado);
        diferenciaActual = diferencia;
        const tieneDiferencia = Math.abs(diferencia) > TOLERANCIA;

        totalRealEl.textContent = TheBury.formatCurrency(totalReal);
        diferenciaValorEl.textContent = conSigno(diferencia, TheBury.formatCurrency);
        const importe = TheBury.formatCurrency(Math.abs(diferencia));

        if (!tieneDiferencia) {
            setStatus({
                label: 'Exacto',
                help: 'El efectivo contado coincide con lo esperado.',
                icon: 'check_circle',
                resultado: 'is-ok',
                tone: {
                    badge: 'chip-ok',
                    icon: 'text-emerald-500',
                    panel: 'border-slate-200 bg-white dark:border-slate-700 dark:bg-slate-900/40'
                }
            });
        } else if (diferencia > 0) {
            setStatus({
                label: 'Sobrante',
                help: `Sobran ${importe}: justificá la diferencia en pesos.`,
                icon: 'trending_up',
                resultado: 'is-warn',
                tone: {
                    badge: 'chip-warn',
                    icon: 'text-amber-500',
                    panel: 'border-amber-400/30 bg-amber-500/10 dark:border-amber-400/30 dark:bg-amber-500/10'
                }
            });
        } else {
            setStatus({
                label: 'Faltante',
                help: `Faltan ${importe}: justificá la diferencia en pesos.`,
                icon: 'trending_down',
                resultado: 'is-bad',
                tone: {
                    badge: 'chip-bad',
                    icon: 'text-rose-500',
                    panel: 'border-rose-500/20 bg-rose-500/10 dark:border-rose-500/20 dark:bg-rose-500/10'
                }
            });
        }

        justificacionEl.disabled = !tieneDiferencia;
        justificacionWrapEl?.classList.toggle('hidden', !tieneDiferencia);
        if (!tieneDiferencia) {
            justificacionEl.value = '';
        }
    }

    inputs.forEach(input => input.addEventListener('input', recalcular));

    // ── Arqueo de dólares billete (L6): diferencia en vivo contra el esperado del servidor, con su propia tolerancia. ──
    const usdBloque = document.querySelector('[data-arqueo-usd]');
    const usdInput = usdBloque?.querySelector('[data-arqueo-usd-input]');
    const usdEsperado = Number.parseFloat(usdBloque?.dataset.esperado) || 0;
    const usdObligatorio = !!usdInput?.required;
    const usdValorEl = usdBloque?.querySelector('[data-arqueo-usd-valor]');
    const usdStatusEl = usdBloque?.querySelector('[data-arqueo-usd-status]');
    const usdHelpEl = usdBloque?.querySelector('[data-arqueo-usd-help]');
    const usdResultadoEl = usdBloque?.querySelector('[data-arqueo-usd-resultado]');
    const usdJustWrap = document.querySelector('[data-caja-justificacion-usd]');
    const usdJust = usdJustWrap?.querySelector('textarea');
    const usdJustError = document.querySelector('[data-caja-justificacion-usd-error]');
    const usdContadoError = document.querySelector('[data-caja-dolares-error]');
    let diferenciaUsd = 0;

    function recalcularUsd() {
        if (!usdInput) return;
        const vacio = usdInput.value.trim() === '';
        // Sin dólares esperados, un campo vacío o en cero no es un arqueo: no hay nada que justificar.
        const sinArqueo = vacio || (!usdObligatorio && (Number.parseFloat(usdInput.value) || 0) === 0);
        diferenciaUsd = sinArqueo ? 0 : restarEnCentavos(Number.parseFloat(usdInput.value) || 0, usdEsperado);
        const conDiferencia = Math.abs(diferenciaUsd) > TOLERANCIA_USD;
        usdResultadoEl?.classList.remove('is-ok', 'is-warn', 'is-bad');
        if (vacio) {
            usdValorEl.textContent = '—';
            usdStatusEl.style.visibility = 'hidden';
            usdHelpEl.textContent = usdObligatorio ? 'Ingresá los dólares contados para ver la diferencia.' : 'Sin dólares declarados.';
        } else {
            usdValorEl.textContent = conSigno(diferenciaUsd, usd);
            usdStatusEl.style.visibility = 'visible';
            escribirEstado(usdStatusEl, !conDiferencia ? 'Exacto' : (diferenciaUsd > 0 ? 'Sobrante' : 'Faltante'), 'dólares');
            usdStatusEl.className = `chip ${!conDiferencia ? 'chip-ok' : (diferenciaUsd > 0 ? 'chip-warn' : 'chip-bad')}`;
            usdResultadoEl?.classList.add(!conDiferencia ? 'is-ok' : (diferenciaUsd > 0 ? 'is-warn' : 'is-bad'));
            usdHelpEl.textContent = !conDiferencia
                ? 'Los dólares coinciden con lo esperado.'
                : `${diferenciaUsd > 0 ? 'Sobran' : 'Faltan'} ${usd(Math.abs(diferenciaUsd))}: justificá la diferencia en dólares.`;
        }
        usdJustWrap?.classList.toggle('hidden', !conDiferencia);
    }

    function setErrorCampo(campo, errorEl, mensaje) {
        if (!campo) return;
        if (errorEl) errorEl.textContent = mensaje;
        if (mensaje === '') {
            campo.classList.remove('input-validation-error');
            document.querySelector(`[data-valmsg-for="${campo.name}"]`)?.replaceChildren();
        }
        campo.setAttribute('aria-invalid', mensaje ? 'true' : 'false');
        if (mensaje) nudge(campo);
    }

    usdInput?.addEventListener('input', () => {
        recalcularUsd();
        if (usdInput.value.trim() !== '' && usdInput.getAttribute('aria-invalid') === 'true') setErrorCampo(usdInput, usdContadoError, '');
    });
    usdJust?.addEventListener('input', () => {
        if (usdJust.value.trim()) setErrorCampo(usdJust, usdJustError, '');
    });

    // La justificación es obligatoria cuando hay diferencia. El servidor sigue siendo la autoridad;
    // esto solo evita el viaje de ida y vuelta y deja el error pegado al campo.
    const form = document.getElementById('form-cerrar');
    // Span propio: jquery.validate.unobtrusive vacía el de asp-validation-for al validar el formulario.
    const justificacionErrorEl = document.querySelector('[data-caja-justificacion-error]');
    const justificacionErrorServidorEl = document.querySelector('[data-valmsg-for="JustificacionDiferencia"]');
    // Mismo texto que el servidor (DiferenciaCajaSinJustificacionException.MensajePesos) y la misma voz que el de dólares.
    const MENSAJE_JUSTIFICACION = 'Justificá la diferencia en pesos para cerrar la caja.';

    const efectivoEl = inputs[0];
    const efectivoErrorEl = document.querySelector('[data-caja-efectivo-error]');
    const MENSAJE_EFECTIVO = 'Ingresá el efectivo contado para poder cerrar la caja.';

    // Reinicia la animacion (reflow) para que el nudge se repita en cada intento de envio.
    function nudge(el) {
        el.classList.remove('is-nudge');
        void el.offsetWidth;
        el.classList.add('is-nudge');
    }

    function setErrorJustificacion(mensaje) {
        if (justificacionErrorEl) {
            justificacionErrorEl.textContent = mensaje;
        }
        if (mensaje === '' && justificacionErrorServidorEl) {
            justificacionErrorServidorEl.textContent = '';
        }
        justificacionEl.setAttribute('aria-invalid', mensaje ? 'true' : 'false');
        if (mensaje) {
            nudge(justificacionEl);
        }
    }

    function setErrorEfectivo(mensaje) {
        if (!efectivoEl) {
            return;
        }
        if (efectivoErrorEl) {
            efectivoErrorEl.textContent = mensaje;
        }
        if (mensaje === '') {
            efectivoEl.classList.remove('input-validation-error');
            document.querySelector('[data-valmsg-for="EfectivoContado"]')?.replaceChildren();
        }
        efectivoEl.setAttribute('aria-invalid', mensaje ? 'true' : 'false');
        if (mensaje) {
            nudge(efectivoEl);
        }
    }

    // «$ 1.000,00 contados y US$ 50,00»: los dólares solo si hubo arqueo (obligatorio o declarado).
    function resumenContado() {
        let pesos = 0;
        inputs.forEach(input => { pesos += parseFloat(input.value) || 0; });
        const texto = [`${TheBury.formatCurrency(pesos)} contados`];
        const dolares = usdInput ? Number.parseFloat(usdInput.value) || 0 : 0;
        if (usdInput && usdInput.value.trim() !== '' && (usdObligatorio || dolares > 0)) {
            texto.push(usd(dolares));
        }
        return texto.join(' y ');
    }

    form?.addEventListener('submit', event => {
        // Todos los problemas a la vez (como el servidor); el foco va al primero.
        const invalidos = [];
        if (efectivoEl && efectivoEl.value.trim() === '') {
            setErrorEfectivo(MENSAJE_EFECTIVO);
            invalidos.push(efectivoEl);
        }

        if (!justificacionEl.disabled && !justificacionEl.value.trim()) {
            setErrorJustificacion(MENSAJE_JUSTIFICACION);
            invalidos.push(justificacionEl);
        }

        if (usdInput && usdObligatorio && usdInput.value.trim() === '') {
            setErrorCampo(usdInput, usdContadoError, 'Ingresá los dólares contados para poder cerrar la caja.');
            invalidos.push(usdInput);
        }

        if (usdJust && Math.abs(diferenciaUsd) > TOLERANCIA_USD && !usdJust.value.trim()) {
            setErrorCampo(usdJust, usdJustError, 'Justificá la diferencia en dólares para cerrar la caja.');
            invalidos.push(usdJust);
        }

        if (invalidos.length > 0) {
            event.preventDefault();
            invalidos[0].focus();
            return;
        }

        // Cierre irreversible: segunda confirmación explícita, con la diferencia de cada moneda o, si no hay, con lo contado
        // (decisión del propietario, 2026-12-20: también el cierre exacto se confirma).
        const partes = [];
        if (Math.abs(diferenciaActual) > TOLERANCIA) {
            partes.push(`${diferenciaActual > 0 ? 'un sobrante' : 'un faltante'} de ${TheBury.formatCurrency(Math.abs(diferenciaActual))}`);
        }
        if (Math.abs(diferenciaUsd) > TOLERANCIA_USD) {
            partes.push(`${diferenciaUsd > 0 ? 'un sobrante' : 'un faltante'} de ${usd(Math.abs(diferenciaUsd))}`);
        }
        if (!cierreConfirmado) {
            event.preventDefault();
            const mensaje = partes.length > 0
                ? `Vas a cerrar la caja con ${partes.join(' y ')}. El cierre es irreversible. ¿Confirmás?`
                : `Vas a cerrar la caja sin diferencias (${resumenContado()}). El cierre es irreversible. ¿Confirmás?`;
            TheBury.confirmAction(
                mensaje,
                () => {
                    cierreConfirmado = true;
                    form.requestSubmit();
                });
        }
    });

    efectivoEl?.addEventListener('input', () => {
        if (efectivoEl.value.trim() !== '' && efectivoEl.getAttribute('aria-invalid') === 'true') {
            setErrorEfectivo('');
        }
    });

    justificacionEl.addEventListener('input', () => {
        if (justificacionEl.value.trim()) {
            setErrorJustificacion('');
        }
    });

    // Initial calculation (e.g. on validation roundtrip)
    recalcular();
    recalcularUsd();

    if (justificacionErrorServidorEl?.textContent.trim()) {
        justificacionEl.setAttribute('aria-invalid', 'true');
        nudge(justificacionEl);
        justificacionEl.focus();
    } else if (efectivoEl?.classList.contains('input-validation-error')) {
        nudge(efectivoEl);
    } else {
        // Errores del servidor en el arqueo de dólares: el bloque visible y el foco en el primer campo con error.
        const campoUsd = [usdInput, usdJust].find(c => c && document.querySelector(`[data-valmsg-for="${c.name}"]`)?.textContent.trim());
        if (campoUsd) {
            usdJustWrap?.classList.remove('hidden');
            campoUsd.closest('details')?.setAttribute('open', '');
            campoUsd.setAttribute('aria-invalid', 'true');
            campoUsd.focus();
        }
    }

    TheBury.autoDismissToasts();
});
