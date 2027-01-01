/* cuenta-por-pagar-comprobante.js — «Cargar un comprobante» de Cuentas por pagar (CuentaPorPagar/Crear_tw). NO decide nada: arma la
   pantalla y ayuda a leerla; el servidor vuelve a controlar todo al registrar (neto más IVA igual al total, fechas, unicidad).
   - D9 A: el total no se escribe; es el neto más el IVA, a la vista ([data-cxp-total-comprobante-texto]) y en el campo oculto
     ImporteTotal ([data-cxp-total-comprobante]), en centavos exactos.
   - P-17: si el neto o el IVA tienen un importe ambiguo («121.000») o mal escrito que todavía no se corrigió, el total muestra «—»
     y no un número falso (lo sabe input-rules.js: window.montoSinCorregir). Se recalcula al escribir, al cambiar y al salir.
   - Tanda 5 (S-10 a): «Contado», «A 30 días» y «A 60 días» ponen el vencimiento desde la fecha de emisión (y lo corren si cambia
     la emisión); con nota de crédito no se piden ni se envían el vencimiento ni la orden ([data-cxp-sin-nota-credito]).
   - B-3: al cambiar el número, el tipo o el proveedor, pregunta (solo lectura) si ya se cargó uno con los mismos dígitos y lo avisa
     junto al número. Es un aviso: no frena el envío.
   - Sin orden: al elegir el proveedor, «Orden de compra (opcional)» muestra las suyas (solo lectura).
   - Desde una orden (S-05): el panel muestra los importes de la orden elegida; «Usar los importes de la orden» los copia solo si
     se toca (nunca solos, D-03) y la comparación dice si la factura suma lo mismo que la orden. */
(function () {
    'use strict';

    var ANCHO_CON_PANEL = '(min-width: 64rem)';

    function centavos(valor) {
        var n = parseFloat(valor);
        return isFinite(n) ? Math.round(n * 100) : 0;
    }

    function moneda(enCentavos) {
        return TheBury.formatCurrency(enCentavos / 100);
    }

    // Sin input-rules.js (harness) ningún importe queda pendiente de corregir.
    function sinCorregir(campo) {
        return typeof window.montoSinCorregir === 'function' && !!window.montoSinCorregir(campo);
    }

    // Fechas del campo date (aaaa-mm-dd) como días UTC: sumar días no depende de la zona horaria ni del cambio de hora.
    function sumarDias(iso, dias) {
        var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso || '');
        if (!m) return '';
        return new Date(Date.UTC(Number(m[1]), Number(m[2]) - 1, Number(m[3]) + dias)).toISOString().slice(0, 10);
    }

    function escribir(el, texto) {
        if (el && el.textContent !== texto) el.textContent = texto;
    }

    // Lecturas JSON del propio servidor: la que sigue en camino se cancela al pedir otra. Si falla, llega una lista vacía.
    function lector() {
        var enCurso = null;
        return {
            cancelar: function () {
                if (enCurso) enCurso.abort();
                enCurso = null;
            },
            leer: function (url, alLlegar) {
                this.cancelar();
                var control = new AbortController();
                enCurso = control;
                fetch(url, { headers: { Accept: 'application/json' }, signal: control.signal })
                    .then(function (r) { return r.ok ? r.json() : []; })
                    .then(function (datos) { if (enCurso === control) alLlegar(Array.isArray(datos) ? datos : []); })
                    .catch(function () { if (enCurso === control) alLlegar([]); });
            }
        };
    }

    function iniciar(form) {
        var neto = form.querySelector('[data-cxp-neto]');
        var iva = form.querySelector('[data-cxp-iva]');
        var total = form.querySelector('[data-cxp-total-comprobante]');
        var texto = form.querySelector('[data-cxp-total-comprobante-texto]');
        if (!neto || !iva || !total || !texto) return;

        var panel = iniciarPanel(form, neto, iva);

        function actualizar() {
            if (sinCorregir(neto) || sinCorregir(iva)) {
                // El navegador lee «121.000» como 121: ese total sería falso. El envío lo frena input-rules.js.
                total.value = '';
                escribir(texto, '—');
            } else {
                var suma = centavos(neto.value) + centavos(iva.value);
                total.value = neto.value === '' && iva.value === '' ? '' : (suma / 100).toFixed(2);
                escribir(texto, moneda(suma));
            }
            if (panel) panel.comparar();
        }

        ['input', 'change', 'blur'].forEach(function (evento) {
            neto.addEventListener(evento, actualizar);
            iva.addEventListener(evento, actualizar);
        });
        actualizar();

        iniciarTipo(form);
        iniciarPlazos(form);
        iniciarOrdenesDelProveedor(form);
        var buscarParecidos = iniciarParecidos(form);
        form.addEventListener('change', function (e) {
            var el = e.target;
            if (el instanceof HTMLInputElement && (el.name === 'NumeroComprobante' || el.name === 'Tipo' || el.name === 'ProveedorId')) {
                buscarParecidos();
            }
        });
        // Vuelto del servidor con un error, el número escrito se revisa de nuevo.
        buscarParecidos();
    }

    // Nota de crédito: sin vencimiento ni orden. Oculto y deshabilitado, no viaja.
    function iniciarTipo(form) {
        function aplicar() {
            var elegido = form.querySelector('input[name="Tipo"]:checked');
            var esNotaCredito = !!elegido && elegido.value === 'NotaCredito';
            form.querySelectorAll('[data-cxp-sin-nota-credito]').forEach(function (zona) {
                zona.hidden = esNotaCredito;
                zona.querySelectorAll('input, select, textarea, button').forEach(function (campo) { campo.disabled = esNotaCredito; });
            });
        }
        form.addEventListener('change', function (e) {
            if (e.target instanceof HTMLInputElement && e.target.name === 'Tipo') aplicar();
        });
        aplicar();
    }

    // «Contado», «A 30 días», «A 60 días»: el vencimiento es la emisión más esos días. El botón que coincide queda marcado y, si
    // cambia la emisión, el vencimiento se corre con ella.
    function iniciarPlazos(form) {
        var emision = form.querySelector('[data-cxp-emision]');
        var vence = form.querySelector('[data-cxp-vence]');
        var botones = form.querySelectorAll('[data-cxp-plazo]');
        if (!emision || !vence || !botones.length) return;
        var elegido = null;

        function marcar() {
            elegido = null;
            botones.forEach(function (b) {
                var dias = Number(b.getAttribute('data-cxp-plazo'));
                var coincide = vence.value !== '' && vence.value === sumarDias(emision.value, dias);
                b.setAttribute('aria-pressed', coincide ? 'true' : 'false');
                if (coincide && elegido === null) elegido = dias;
            });
        }

        botones.forEach(function (b) {
            b.addEventListener('click', function () {
                if (!emision.value) {
                    emision.focus();
                    return;
                }
                vence.value = sumarDias(emision.value, Number(b.getAttribute('data-cxp-plazo')));
                vence.dispatchEvent(new Event('change', { bubbles: true }));
            });
        });
        emision.addEventListener('change', function () {
            if (elegido !== null && emision.value) vence.value = sumarDias(emision.value, elegido);
            marcar();
        });
        vence.addEventListener('input', marcar);
        vence.addEventListener('change', marcar);
        marcar();
    }

    // B-3: «Ya cargaste A-1-1234 el 12/12/2026 por $ 9.000,00 (Ver).» El texto lo arma el servidor; acá solo se pone a la vista.
    function iniciarParecidos(form) {
        var zona = form.querySelector('[data-cxp-parecidos]');
        var numero = form.querySelector('[data-cxp-numero]');
        if (!zona || !numero) return function () { };
        var lectura = lector();

        function mostrar(parecidos) {
            zona.replaceChildren();
            if (!parecidos.length) return;
            var vuelta = encodeURIComponent(window.location.pathname + window.location.search);
            parecidos.forEach(function (p) {
                var renglon = document.createElement('p');
                renglon.className = 'cxp-parecidos__aviso';
                var icono = document.createElement('span');
                icono.className = 'material-symbols-outlined';
                icono.setAttribute('aria-hidden', 'true');
                icono.textContent = 'warning';
                var ver = document.createElement('a');
                ver.className = 'erp-enlace';
                ver.href = String(p.url) + (String(p.url).indexOf('?') === -1 ? '?' : '&') + 'returnUrl=' + vuelta;
                ver.textContent = 'Ver';
                // El texto y «Ver» en una sola pieza: el renglón es flex (ícono y texto) y cada nodo suelto sería una columna.
                var texto = document.createElement('span');
                texto.append(String(p.texto || '') + ' (', ver, ').');
                renglon.append(icono, texto);
                zona.append(renglon);
            });
            var sigue = document.createElement('p');
            sigue.className = 'erp-campo__ayuda';
            sigue.textContent = 'Si es otro comprobante, seguí.';
            zona.append(sigue);
        }

        return function buscar() {
            var proveedor = form.querySelector('[name="ProveedorId"]');
            var tipo = form.querySelector('input[name="Tipo"]:checked');
            var escrito = numero.value.trim();
            if (!proveedor || !proveedor.value || !tipo || !/\d/.test(escrito)) {
                lectura.cancelar();
                mostrar([]);
                return;
            }
            lectura.leer(zona.getAttribute('data-url') + '?proveedorId=' + encodeURIComponent(proveedor.value)
                + '&tipo=' + encodeURIComponent(tipo.value) + '&numero=' + encodeURIComponent(escrito), mostrar);
        };
    }

    // Sin orden: «Orden de compra (opcional)» con las órdenes del proveedor elegido en el buscador.
    function iniciarOrdenesDelProveedor(form) {
        var lista = form.querySelector('select[data-cxp-ordenes]');
        var proveedor = form.querySelector('input[type="hidden"][name="ProveedorId"]');
        if (!lista || !proveedor) return;
        var lectura = lector();
        var sinOrden = lista.options[0];

        proveedor.addEventListener('change', function () {
            lista.replaceChildren(sinOrden);
            if (!proveedor.value) {
                lectura.cancelar();
                return;
            }
            lectura.leer(lista.getAttribute('data-url') + '?proveedorId=' + encodeURIComponent(proveedor.value), function (ordenes) {
                lista.replaceChildren(sinOrden);
                ordenes.forEach(function (o) { lista.add(new Option(String(o.numero), String(o.id))); });
            });
        });
    }

    // S-05: el panel de la orden. Los datos de cada orden vienen del servidor en su opción (o en el campo oculto si es una sola).
    function iniciarPanel(form, neto, iva) {
        var panel = form.querySelector('[data-cxp-orden-panel]');
        var fuente = panel && panel.querySelector('[data-cxp-orden]');
        if (!panel || !fuente) return null;
        var comparacion = panel.querySelector('[data-cxp-comparacion]');
        var espera = 0;

        function leerDato(nombre) {
            var d = fuente instanceof HTMLSelectElement ? fuente.selectedOptions[0] : fuente;
            return d ? d.getAttribute('data-' + nombre) || '' : '';
        }

        function textoComparacion() {
            if (sinCorregir(neto) || sinCorregir(iva) || (neto.value === '' && iva.value === '')) {
                return 'Escribí el neto y el IVA, o usá los importes de la orden.';
            }
            var suma = centavos(neto.value) + centavos(iva.value);
            var deLaOrden = centavos(leerDato('total'));
            var recibido = centavos(leerDato('recibido'));
            var inicio = 'La factura suma ' + moneda(suma) + ': ';
            if (suma === deLaOrden) return inicio + 'igual que la orden.';
            if (recibido > 0 && recibido !== deLaOrden && suma === recibido) return inicio + 'igual que lo recibido.';
            return inicio + moneda(Math.abs(suma - deLaOrden)) + (suma > deLaOrden ? ' más' : ' menos') + ' que la orden.';
        }

        // Es una región viva: se escribe un rato después de la última tecla, no con cada una.
        function comparar() {
            window.clearTimeout(espera);
            espera = window.setTimeout(function () { escribir(comparacion, textoComparacion()); }, 300);
        }

        function mostrarOrden() {
            escribir(panel.querySelector('[data-cxp-orden-resumen]'), leerDato('resumen'));
            escribir(panel.querySelector('[data-cxp-orden-total]'), leerDato('total-texto'));
            escribir(panel.querySelector('[data-cxp-orden-iva]'), leerDato('iva-texto'));
            escribir(panel.querySelector('[data-cxp-orden-unidades]'), leerDato('unidades'));
            escribir(panel.querySelector('[data-cxp-orden-recibido]'), leerDato('recibido-texto'));
            var yaFacturada = panel.querySelector('[data-cxp-orden-facturada]');
            if (yaFacturada) yaFacturada.hidden = leerDato('facturada') !== 'true';
            comparar();
        }

        var usar = panel.querySelector('[data-cxp-usar-orden]');
        if (usar) {
            usar.addEventListener('click', function () {
                neto.value = leerDato('neto');
                iva.value = leerDato('iva');
                neto.dispatchEvent(new Event('input', { bubbles: true }));
                iva.dispatchEvent(new Event('input', { bubbles: true }));
            });
        }
        fuente.addEventListener('change', mostrarOrden);

        // A 390 el panel empieza plegado; con lugar al costado, abierto.
        if (window.matchMedia) {
            var ancho = window.matchMedia(ANCHO_CON_PANEL);
            panel.open = ancho.matches;
            ancho.addEventListener('change', function (e) { panel.open = e.matches; });
        }
        mostrarOrden();
        return { comparar: comparar };
    }

    document.addEventListener('DOMContentLoaded', function () {
        Array.prototype.forEach.call(document.querySelectorAll('form[data-cxp-comprobante]'), iniciar);
    });
})();
