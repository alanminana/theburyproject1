// Fase 4.8: «Moneda de cobro» antes de confirmar una venta en efectivo (pesos o dólares billete).
// Etapa 2 (decisión 4): «Pesos y dólares» (MIX): una parte en dólares billete, sin vuelto, y el resto en pesos en efectivo.
// Solo ayuda al operador (equivalente, vuelto, faltante); el servidor recalcula y exige todo al confirmar.
(function () {
    'use strict';

    const { formatCurrency, formatUsd, cuentaEnRenglones } = window.TheBury;

    // "$ 23.959,09" → 23959.09 (formato es-AR de la pantalla).
    function parsearPesos(texto) {
        if (!texto) return null;
        const limpio = String(texto).replace(/[^\d,.-]/g, '').replace(/\./g, '').replace(',', '.');
        const valor = Number.parseFloat(limpio);
        return Number.isFinite(valor) ? valor : null;
    }

    function redondear(valor) {
        return Math.round((valor + Number.EPSILON) * 100) / 100;
    }

    function estado(root) {
        const elegido = root.querySelector('[data-moneda-cobro-opcion]:checked');
        return elegido ? elegido.value : 'ARS';
    }

    function totalDe(root) {
        if (root.dataset.total) return Number.parseFloat(root.dataset.total);
        const fuente = root.dataset.totalFuente ? document.querySelector(root.dataset.totalFuente) : null;
        return fuente ? parsearPesos(fuente.textContent) : null;
    }

    function recibeDolares(moneda) {
        return moneda === 'USD' || moneda === 'MIX';
    }

    // Lo que falta para poder cobrar, con lo que se puede hacer.
    const SI_NO_ALCANZA = 'Pedí esa diferencia o elegí «Pesos y dólares» para cobrar el resto en pesos.';
    const falta = (montoUsd, mensaje) => ({ valido: false, montoUsd, mensaje });
    const vueltoExcedido = (montoUsd, vuelto, maximo) =>
        falta(montoUsd, `El vuelto sería ${formatCurrency(vuelto)} y tiene que ser menor a ${formatCurrency(maximo)}. Recibí menos dólares.`);

    // La cuenta que ve el cajero: el dólar aplicado, los importes y, destacado, lo que entrega o le falta cobrar.
    const renglonDolar = (root) => (
        { concepto: 'Dólar a', importe: formatCurrency(Number.parseFloat(root.dataset.tipoCambio)), nota: root.dataset.origenCotizacion });
    const renglonEnPesos = (usd, equivalente) => ({ concepto: `${formatUsd(usd)} en pesos`, importe: formatCurrency(equivalente) });
    const renglonVuelto = (vuelto) => ({ concepto: 'Vuelto en pesos', importe: formatCurrency(vuelto), resultado: true });
    const resumenConVuelto = (usd, vuelto) => `${formatUsd(usd)} en billetes · Vuelto en pesos: ${formatCurrency(vuelto)}`;

    // Pesos y dólares: los billetes no pueden cubrir todo (para eso está «Dólares billete»); el resto se cobra en pesos.
    function evaluarMixto(root, usd, equivalente) {
        const totalUsd = Number.parseFloat(root.dataset.totalUsd || '');
        const total = totalDe(root);
        const cubreTodo = (Number.isFinite(totalUsd) && totalUsd > 0 && usd >= totalUsd)
            || (total !== null && Number.isFinite(total) && equivalente >= total);
        if (cubreTodo) return falta(usd, 'Los dólares alcanzan para toda la venta: elegí «Dólares billete» y el vuelto se da en pesos.');
        const cuenta = [renglonDolar(root), renglonEnPesos(usd, equivalente)];
        if (total === null || !Number.isFinite(total)) {
            return { valido: true, montoUsd: usd, cuenta, resumen: `${formatUsd(usd)} en billetes y el resto en pesos` };
        }
        const resto = formatCurrency(redondear(total - equivalente));
        return {
            valido: true,
            montoUsd: usd,
            cuenta: [...cuenta, { concepto: 'Resto a cobrar en pesos', importe: resto, resultado: true }],
            resumen: `${formatUsd(usd)} en billetes y ${resto} en pesos`
        };
    }

    // Resultado del cálculo: null si eligió pesos; si no, { valido, montoUsd } con lo que falta (mensaje) o con la cuenta y su resumen.
    function evaluar(root) {
        const moneda = estado(root);
        if (root.hidden || !recibeDolares(moneda)) return null;
        const input = root.querySelector('[data-moneda-cobro-usd]');
        const usd = Number.parseFloat(input?.value || '');
        const tipoCambio = Number.parseFloat(root.dataset.tipoCambio);
        const vueltoMaximo = Number.parseFloat(root.dataset.vueltoMaximo);
        if (!Number.isFinite(usd) || usd <= 0) {
            return { valido: false, sinMonto: true, mensaje: 'Escribí cuántos dólares entrega el cliente.' };
        }
        const equivalente = redondear(usd * tipoCambio);
        if (moneda === 'MIX') return evaluarMixto(root, usd, equivalente);
        // Fase 4.9: venta pactada en dólares. La cobertura se mide en US$ contra el total pactado (como el servidor) y el vuelto es el
        // excedente en US$ llevado a pesos.
        const totalUsd = Number.parseFloat(root.dataset.totalUsd || '');
        if (Number.isFinite(totalUsd) && totalUsd > 0) {
            if (usd < totalUsd) {
                return falta(usd, `Faltan ${formatUsd(redondear(totalUsd - usd))} para llegar a ${formatUsd(totalUsd)}. ${SI_NO_ALCANZA}`);
            }
            const vueltoUsd = redondear(usd - totalUsd);
            const vueltoPesos = redondear(vueltoUsd * tipoCambio);
            if (vueltoPesos >= vueltoMaximo) return vueltoExcedido(usd, vueltoPesos, vueltoMaximo);
            return {
                valido: true,
                montoUsd: usd,
                cuenta: [
                    { concepto: 'Total de la venta', importe: formatUsd(totalUsd) },
                    { concepto: 'Vuelto en dólares', importe: formatUsd(vueltoUsd) },
                    renglonDolar(root),
                    renglonVuelto(vueltoPesos)
                ],
                resumen: resumenConVuelto(usd, vueltoPesos)
            };
        }
        const total = totalDe(root);
        if (total === null || !Number.isFinite(total)) {
            return {
                valido: true, montoUsd: usd, resumen: `${formatUsd(usd)} en billetes`,
                cuenta: [renglonDolar(root), renglonEnPesos(usd, equivalente)]
            };
        }
        if (equivalente < total) {
            return falta(usd, `${formatUsd(usd)} son ${formatCurrency(equivalente)}: faltan ${formatCurrency(redondear(total - equivalente))} para llegar a ${formatCurrency(total)}. ${SI_NO_ALCANZA}`);
        }
        const vuelto = redondear(equivalente - total);
        if (vuelto >= vueltoMaximo) return vueltoExcedido(usd, vuelto, vueltoMaximo);
        return {
            valido: true,
            montoUsd: usd,
            cuenta: [
                renglonDolar(root),
                renglonEnPesos(usd, equivalente),
                { concepto: 'Total de la venta', importe: formatCurrency(total) },
                renglonVuelto(vuelto)
            ],
            resumen: resumenConVuelto(usd, vuelto)
        };
    }

    // Junto al campo: la cuenta en renglones o lo que falta. Con el campo vacío todavía no hay nada para decir.
    function pintarCuenta(root, resultado) {
        const conError = !!resultado && !resultado.valido && !resultado.sinMonto;
        const campo = root.querySelector('[data-moneda-cobro-usd]');
        if (conError) campo?.setAttribute('aria-invalid', 'true');
        else campo?.removeAttribute('aria-invalid');
        const destino = root.querySelector('[data-moneda-cobro-calculo]');
        if (!destino) return;
        destino.replaceChildren();
        if (conError) {
            const aviso = document.createElement('p');
            aviso.className = 'erp-campo__error';
            aviso.textContent = resultado.mensaje;
            destino.append(aviso);
        } else if (resultado?.cuenta) destino.append(cuentaEnRenglones(resultado.cuenta));
    }

    // Asistente de la venta: el bloque se ve solo con el medio «Efectivo». Se recalcula en cada refresco porque el asistente
    // puede reconstruir las opciones o fijar el medio por código sin disparar «change».
    function sincronizarMedio(root) {
        if (!root.dataset.medioFuente) return;
        const medio = document.querySelector(root.dataset.medioFuente);
        const esEfectivo = !!medio && medio.value === root.dataset.medioEfectivo;
        root.hidden = !esEfectivo;
        if (!esEfectivo) {
            const pesos = root.querySelector('[data-moneda-cobro-opcion][value="ARS"]');
            if (pesos) pesos.checked = true;
        }
    }

    // Venta pactada en dólares: quien arma el bloque fija su total pactado (data-total-usd); sin él, la venta es en pesos.
    function ventaEnDolares(root) {
        const totalUsd = Number.parseFloat(root.dataset.totalUsd || '');
        return Number.isFinite(totalUsd) && totalUsd > 0;
    }

    function refrescar(root) {
        sincronizarMedio(root);
        const enDolares = ventaEnDolares(root);
        root.querySelectorAll('[data-moneda-cobro-ayuda]').forEach((s) => {
            s.hidden = (s.dataset.monedaCobroAyuda === 'USD') !== enDolares;
        });
        const moneda = estado(root);
        const dolares = recibeDolares(moneda);
        const panel = root.querySelector('[data-moneda-cobro-dolares]');
        if (panel) panel.hidden = !dolares;
        root.querySelectorAll('[data-moneda-cobro-condiciones]').forEach((p) => {
            p.hidden = p.dataset.monedaCobroCondiciones !== moneda;
        });
        pintarCuenta(root, evaluar(root));
    }

    function volverAPesos(root) {
        const pesos = root.querySelector('[data-moneda-cobro-opcion][value="ARS"]');
        if (pesos) pesos.checked = true;
        refrescar(root);
    }

    function iniciar(root) {
        if (root.dataset.monedaCobroIniciado) return;
        root.dataset.monedaCobroIniciado = '1';
        root.addEventListener('change', () => refrescar(root));
        root.addEventListener('input', () => refrescar(root));
        if (root.dataset.medioFuente) {
            const medio = document.querySelector(root.dataset.medioFuente);
            medio?.addEventListener('change', () => refrescar(root));
            if (medio) new MutationObserver(() => refrescar(root)).observe(medio, { childList: true, subtree: true, attributes: true });
        }
        if (root.dataset.totalFuente) {
            const fuente = document.querySelector(root.dataset.totalFuente);
            if (fuente) new MutationObserver(() => refrescar(root)).observe(fuente, { childList: true, characterData: true, subtree: true });
        }
        refrescar(root);
    }

    // Antes de enviar una confirmación: con dólares billete inválidos no se envía (ni se guarda la venta).
    document.addEventListener('submit', (event) => {
        const submitter = event.submitter;
        if (!submitter || submitter.name !== 'accionConfirmacion' || !/^confirmar/.test(submitter.value)) return;
        const root = event.target.querySelector('[data-moneda-cobro]');
        if (!root) return;
        // El asistente de la venta usa el mismo submit para avanzar de paso: solo se valida el envío real (paso «Revisión»).
        const pasoActivo = [...document.querySelectorAll('[data-step][aria-selected="true"]')].find((p) => p.offsetParent !== null)
            ?? document.querySelector('[data-step][aria-selected="true"]');
        if (pasoActivo && pasoActivo.getAttribute('data-step') !== 'revision') return;
        refrescar(root);
        const resultado = evaluar(root);
        if (resultado && !resultado.valido) {
            event.preventDefault();
            event.stopImmediatePropagation();
            // Volver al paso donde está el bloque (en «Revisión» no se ve).
            if (root.offsetParent === null) document.querySelector('[data-step="pago"]')?.click();
            refrescar(root);
            root.scrollIntoView({ block: 'center', behavior: 'smooth' });
            root.querySelector('[data-moneda-cobro-usd]')?.focus({ preventScroll: true });
        }
    }, true);

    window.MonedaCobro = {
        // Modal del cotizador: total de la opción elegida y si el medio es efectivo.
        configurar(root, { total, esEfectivo }) {
            if (!root) return;
            iniciar(root);
            root.dataset.total = Number.isFinite(total) ? String(total) : '';
            root.hidden = !esEfectivo;
            if (!esEfectivo) volverAPesos(root); else refrescar(root);
        },
        // Cómo paga, en una frase, para revisar la operación; vacío si paga en pesos o si falta algo.
        resumen(root) {
            return (root && evaluar(root)?.resumen) || '';
        },
        // null = pesos; { error } si eligió dólares y el importe no sirve; si no, el objeto para el servidor.
        leer(root) {
            if (!root) return null;
            const resultado = evaluar(root);
            if (!resultado) return null;
            if (!resultado.valido) return { error: resultado.mensaje };
            return {
                moneda: estado(root),
                montoUsd: resultado.montoUsd,
                cotizacionId: Number.parseInt(root.querySelector('[data-moneda-cobro-cotizacion]')?.value || '0', 10),
                clave: root.querySelector('[data-moneda-cobro-clave]')?.value || null
            };
        }
    };

    document.querySelectorAll('[data-moneda-cobro]').forEach(iniciar);

    // Cobro de una cuota de un crédito en dólares: con «Dólares billete», el monto en pesos es el equivalente de los billetes
    // (el servidor lo recalcula con la cotización del cobro). Cambiar el monto invalida la vista previa como siempre.
    function iniciarCuota(root) {
        const destino = document.querySelector(root.dataset.montoDestino);
        const medio = document.querySelector(root.dataset.medioFuente);
        const panel = root.querySelector('[data-cobro-billete-dolares]');
        const usd = root.querySelector('[data-cobro-billete-usd]');
        const calculo = root.querySelector('[data-cobro-billete-calculo]');
        const tipoCambio = Number.parseFloat(root.dataset.tipoCambio);
        // Lo que cancela hoy la deuda de la cuota: el excedente de los billetes es vuelto en pesos (el servidor hace el mismo tope).
        const pesosMaximo = Number.parseFloat(root.dataset.pesosMaximo);

        function elegido() {
            const opcion = root.querySelector('[data-cobro-billete-opcion]:checked');
            return opcion ? opcion.value : 'ARS';
        }

        function avisarCambio() {
            destino?.dispatchEvent(new Event('input', { bubbles: true }));
        }

        // Cambiar la moneda o los dólares invalida la vista previa (y con ella «Confirmar»): con «Dólares billete» y sin importe válido,
        // el servidor la rechaza y no queda una previsualización en pesos que permita cobrar sin recibir los dólares.
        let ultimoEstado = null;
        function avisarSiCambio(estado) {
            if (estado === ultimoEstado) return;
            const primera = ultimoEstado === null;
            ultimoEstado = estado;
            if (!primera) avisarCambio();
        }

        function refrescar() {
            const esEfectivo = !!medio && medio.value === root.dataset.medioEfectivo;
            root.hidden = !esEfectivo;
            if (!esEfectivo) {
                const pesos = root.querySelector('[data-cobro-billete-opcion][value="ARS"]');
                if (pesos) pesos.checked = true;
            }
            const dolares = esEfectivo && elegido() === 'USD';
            if (panel) panel.hidden = !dolares;
            if (usd) {
                usd.disabled = !dolares;
                usd.required = dolares;
            }
            if (destino) destino.readOnly = dolares;
            // «Pagar total» completa pesos: con dólares billete el monto sale de los billetes.
            document.querySelector('[data-pago-total]')?.toggleAttribute('hidden', dolares);
            if (!dolares) {
                if (calculo) calculo.textContent = '';
                avisarSiCambio('ARS');
                return;
            }
            const valor = Number.parseFloat(usd?.value || '');
            if (!Number.isFinite(valor) || valor <= 0) {
                if (calculo) calculo.textContent = 'Ingresá los dólares que entrega el cliente.';
                avisarSiCambio('USD:');
                return;
            }
            const equivalente = redondear(valor * tipoCambio);
            const pesos = Number.isFinite(pesosMaximo) && pesosMaximo > 0 ? Math.min(equivalente, pesosMaximo) : equivalente;
            if (destino && destino.value !== pesos.toFixed(2)) {
                destino.value = pesos.toFixed(2);
                ultimoEstado = `USD:${valor}`;
                avisarCambio();
            } else {
                avisarSiCambio(`USD:${valor}`);
            }
            if (calculo) {
                const base = `${formatUsd(valor)} = ${formatCurrency(equivalente)} a ${formatCurrency(tipoCambio)}`;
                calculo.textContent = equivalente > pesos
                    ? `${base}: cancela ${formatCurrency(pesos)}; vuelto en pesos ${formatCurrency(redondear(equivalente - pesos))}.`
                    : `${base}.`;
            }
        }

        root.addEventListener('change', refrescar);
        usd?.addEventListener('input', refrescar);
        medio?.addEventListener('change', refrescar);
        refrescar();
    }

    document.querySelectorAll('[data-cobro-billete-cuota]').forEach(iniciarCuota);
})();
