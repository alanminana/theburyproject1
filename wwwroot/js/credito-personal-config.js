/* Configuración → Créditos y mora (Crédito personal, Mora, Recálculo de puntajes). Solo presentación: valida y calcula el servidor.
   Lo común (cambios sin guardar, mensajes junto al campo, secciones con errores) está en configuracion-general.js y los diálogos
   ([data-dialogo-abrir], [data-dialogo-cerrar]) en shared-ui.js. */
(function () {
    'use strict';

    function $$(selector, root) {
        return Array.prototype.slice.call((root || document).querySelectorAll(selector));
    }

    function pesos(valor) {
        var n = Number(valor) || 0;
        var decimales = Number.isInteger(n) ? 0 : 2;
        return '$\u00a0' + n.toLocaleString('es-AR', { minimumFractionDigits: decimales, maximumFractionDigits: 2 });
    }

    function avisar(campo, tipo) {
        campo.dispatchEvent(new Event(tipo || 'input', { bubbles: true }));
    }

    function errorDe(campo) {
        return document.getElementById(campo.id + '-error');
    }

    function sinError(campo) {
        campo.removeAttribute('aria-invalid');
        var caja = errorDe(campo);
        if (caja) caja.textContent = '';
    }

    /** Regla entre campos. mensaje vacío = cumple. */
    function regla(campo, mensaje) {
        campo.setCustomValidity(mensaje);
        if (!mensaje && campo.validity.valid && campo.hasAttribute('aria-invalid')) sinError(campo);
    }

    // ── Dependencias: <input data-cfg-depende="id del interruptor"> o un bloque con ese atributo ──
    // Lo que depende de una opción apagada no se ve; se sigue enviando igual, así su valor guardado no cambia.
    $$('[data-cfg-depende]').forEach(function (bloque) {
        var llave = document.getElementById(bloque.getAttribute('data-cfg-depende'));
        if (!llave) return;
        function pintar() {
            if (!llave.checked) {
                $$('input, select, textarea', bloque).forEach(function (c) {
                    if (!c.validity.valid) { c.value = c.defaultValue; sinError(c); }
                });
            }
            bloque.hidden = !llave.checked;
        }
        llave.addEventListener('change', pintar);
        if (llave.form) llave.form.addEventListener('reset', function () { window.setTimeout(pintar, 0); });
        pintar();
    });

    // ── Enlaces a una sección: #s7 la abre y la muestra ──
    function mostrarSeccion() {
        var id = decodeURIComponent(window.location.hash.slice(1));
        var destino = id && document.getElementById(id);
        if (!destino) return;
        var abierta = false;
        for (var d = destino.closest('details'); d; d = d.parentElement && d.parentElement.closest('details')) {
            d.open = true;
            abierta = true;
        }
        if (abierta) destino.scrollIntoView({ block: 'start' });
    }
    window.addEventListener('hashchange', mostrarSeccion);
    mostrarSeccion();

    // ── Importes: el mismo número, con separador de miles, junto al campo ──
    $$('[data-money-hint]').forEach(function (campo) {
        var salida = campo.closest('.credito-renglon, .erp-campo').querySelector('[data-money-out]');
        if (!salida) return;
        function pintar() {
            var n = parseFloat(campo.value);
            salida.textContent = isNaN(n) || Math.abs(n) < 1000 ? '' : '= ' + pesos(n);
        }
        campo.addEventListener('input', pintar);
        document.addEventListener('cfg:restablecido', pintar);
        pintar();
    });

    // ── Ejemplo de cada plan ──
    // Lo calcula el servidor con la misma cuenta que usa al otorgar: acá solo se lee. Es orientativo; al guardar vuelve a validar.
    var formulario = document.getElementById('credito-config-form');
    var general = document.querySelector('[data-recargo-general]');
    var relojes = new Map();
    var pedidos = new Map();

    function cuotasDe(campo) {
        var origen = document.getElementById(campo.getAttribute('data-preview-cuotas-input') || '');
        var n = parseInt(origen ? origen.value : campo.getAttribute('data-preview-cuotas'), 10);
        return isNaN(n) || n < 1 || n > 120 ? null : n;
    }

    function enPalabras(data) {
        var vector = data.cuotas;
        var primera = vector[0].total;
        var ultima = vector[vector.length - 1].total;
        var iguales = primera === ultima ? vector.length : vector.length - 1;
        return pesos(data.totalFinanciado) + ': ' + iguales + (iguales === 1 ? ' cuota' : ' cuotas') + ' de ' + pesos(primera)
            + (primera === ultima ? '' : ' y 1 de ' + pesos(ultima));
    }

    function ejemplo(campo) {
        var salida = document.getElementById(campo.getAttribute('data-preview-target') || '');
        if (!salida) return;
        var propio = campo.value !== '';
        var porcentaje = parseFloat(propio ? campo.value : general && general.value);
        var cuotas = cuotasDe(campo);
        var pedido = (pedidos.get(campo) || 0) + 1;
        pedidos.set(campo, pedido);
        if (cuotas === null || isNaN(porcentaje) || porcentaje < 0 || !campo.validity.valid) {
            salida.textContent = '';
            return;
        }
        fetch(formulario.getAttribute('data-url-recargo') + '?cuotas=' + encodeURIComponent(cuotas) + '&porcentajeRecargoTotal=' + encodeURIComponent(porcentaje),
            { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) {
                if (pedidos.get(campo) !== pedido) return; // ya se escribió otra cosa
                salida.textContent = data ? (salida.getAttribute('data-preview-inicio') || 'Paga ') + enPalabras(data) : '';
            })
            .catch(function () { if (pedidos.get(campo) === pedido) salida.textContent = ''; });
    }

    function programar(campo, tarea) {
        window.clearTimeout(relojes.get(campo));
        relojes.set(campo, window.setTimeout(tarea, 250));
    }

    var ejemplos = $$('[data-preview-porcentaje]');
    ejemplos.forEach(function (campo) {
        function escribir() {
            // Se anuncia recién cuando alguien escribe: al cargar serían varios avisos seguidos.
            var salida = document.getElementById(campo.getAttribute('data-preview-target'));
            if (salida) salida.setAttribute('aria-live', 'polite');
            programar(campo, function () { ejemplo(campo); });
        }
        campo.addEventListener('input', escribir);
        var origen = document.getElementById(campo.getAttribute('data-preview-cuotas-input') || '');
        if (origen) origen.addEventListener('input', escribir);
        ejemplo(campo);
    });
    if (ejemplos.length) document.addEventListener('cfg:restablecido', function () { ejemplos.forEach(ejemplo); });
    if (general) {
        general.addEventListener('input', function () {
            ejemplos.filter(function (c) { return c.value === ''; }).forEach(function (c) { programar(c, function () { ejemplo(c); }); });
        });
    }

    // ── Cuotas sin recargo de un plan ──
    $$('[data-csr-checks]').forEach(function (grupo) {
        var plan = grupo.closest('[data-cuota-card]');
        var resumen = plan.querySelector('[data-csr-resumen]');
        var ayuda = plan.querySelector('[data-csr-ayuda]');
        var total = parseInt(grupo.getAttribute('data-csr-cantidad'), 10) || 0;
        var recargo = plan.querySelector('[data-preview-porcentaje]');
        function pintar() {
            var marcadas = $$('[data-csr-checkbox]', grupo).filter(function (c) { return c.checked; }).map(function (c) { return c.value; });
            resumen.textContent = marcadas.length === 0 ? 'ninguna'
                : marcadas.length === 1 ? marcadas[0]
                : marcadas.slice(0, -1).join(', ') + ' y ' + marcadas[marcadas.length - 1];
            ayuda.textContent = total > 0 && marcadas.length === total && parseFloat(recargo.value) > 0
                ? 'Tiene que quedar al menos una cuota con recargo.' : '';
        }
        grupo.addEventListener('change', pintar);
        recargo.addEventListener('input', pintar);
        document.addEventListener('cfg:restablecido', pintar);
        pintar();
    });

    // ── Reglas entre dos campos ──
    // Se escribe 8 % y se envía la proporción 0.0800, que es como se guarda.
    $$('[data-proporcion-de]').forEach(function (campo) {
        var enviado = document.getElementById(campo.getAttribute('data-proporcion-de'));
        campo.addEventListener('input', function () {
            var n = parseFloat(campo.value);
            if (!isNaN(n)) enviado.value = (n / 100).toFixed(4);
        });
    });
    $$('[data-mayor-que], [data-no-menor-que]').forEach(function (campo) {
        var estricto = campo.hasAttribute('data-mayor-que');
        var otro = document.getElementById(campo.getAttribute(estricto ? 'data-mayor-que' : 'data-no-menor-que'));
        function revisar() {
            var a = parseFloat(campo.value);
            var b = parseFloat(otro.value);
            regla(campo, a < b || (estricto && a === b) ? campo.dataset.msgComparacion : '');
        }
        campo.addEventListener('input', revisar);
        otro.addEventListener('input', revisar);
        document.addEventListener('cfg:restablecido', revisar);
        revisar();
    });
    $$('[data-cuota-nueva]').forEach(function (campo) {
        var cargadas = $$('[data-plan-cuotas]').map(function (c) { return c.value; });
        function revisar() {
            regla(campo, cargadas.indexOf(campo.value) >= 0 ? 'Ya hay un plan de ' + campo.value + (campo.value === '1' ? ' cuota.' : ' cuotas.') : '');
        }
        campo.addEventListener('input', revisar);
        revisar();
    });

    // ── Diálogos ──
    function restaurar(campo) {
        var inicial = campo.getAttribute('data-inicial');
        if (campo.type === 'checkbox') campo.checked = inicial === null ? campo.defaultChecked : inicial === 'si';
        else if (campo.type !== 'hidden') campo.value = inicial === null ? campo.defaultValue : inicial;
        campo.setCustomValidity('');
        sinError(campo);
    }

    $$('dialog[data-credito-dialogo]').forEach(function (dialogo) {
        var propio = dialogo.querySelector('form');
        var aceptar = dialogo.querySelector('[data-credito-aceptar]');
        var afuera = dialogo.querySelector('[data-credito-afuera]');
        var solo = dialogo.hasAttribute('data-credito-solo');
        var campos = $$('input, select, textarea', dialogo);
        var obligatorios = $$('[data-obligatorio]', dialogo);

        // «Cancelar» y Escape: todo vuelve a como estaba al abrir.
        dialogo.addEventListener('close', function () {
            if (propio) {
                propio.reset();
                campos.forEach(sinError);
                propio.dispatchEvent(new CustomEvent('credito:restablecido'));
                return;
            }
            obligatorios.forEach(function (c) { c.required = false; });
            campos.forEach(restaurar);
            if (afuera) afuera.textContent = '';
            // Que la barra, los ejemplos y los importes vuelvan a leer los campos.
            campos.forEach(function (c) { if (c.type !== 'hidden') avisar(c); });
        });
        if (!aceptar) return;

        // Estos diálogos guardan junto con el resto de la pantalla: lo suyo se exige recién al aceptar y, si lo que falta
        // corregir está afuera, se dice acá (el foco no puede salir del diálogo).
        aceptar.addEventListener('click', function (e) {
            // Enter en un campo de la página «toca» el primer botón del formulario, que puede ser este aunque la ventana esté
            // cerrada (sin perfiles, es «Agregar el plan», que guarda solo el plan): se envía como «Guardar cambios».
            if (!dialogo.open) {
                e.preventDefault();
                formulario.requestSubmit(formulario.querySelector('[data-cfg-barra] button[type="submit"]'));
                return;
            }
            obligatorios.forEach(function (c) { c.required = true; });
            if (solo) {
                // Guarda solo lo de esta ventana (formnovalidate): se revisan sus campos y nada más. checkValidity dispara
                // «invalid», que escribe el mensaje junto al campo (configuracion-general.js).
                var malo = campos.filter(function (c) { return c.willValidate && !c.checkValidity(); })[0];
                if (malo) {
                    e.preventDefault();
                    malo.focus();
                }
                return;
            }
            afuera.textContent = '';
            if (campos.some(function (c) { return !c.validity.valid; })) return;
            var resto = Array.prototype.filter.call(formulario.elements, function (c) { return c.willValidate && !dialogo.contains(c) && !c.validity.valid; });
            if (resto.length === 0) return;
            e.preventDefault();
            afuera.textContent = 'Hay otro dato para corregir en la pantalla. Cancelá, corregilo y volvé a intentar.';
            afuera.scrollIntoView({ block: 'nearest' });
        });
        dialogo.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter' || !(e.target instanceof HTMLInputElement)) return;
            e.preventDefault();
            aceptar.click();
        });
    });

    // Al abrir, si ya había cambios sin guardar en la pantalla, el diálogo dice qué pasa con ellos.
    function avisarPendientes(dialogo) {
        var nota = dialogo && dialogo.querySelector('[data-credito-otros]');
        if (!nota) return;
        nota.hidden = !document.querySelector('[data-cfg-barra][data-pendiente]');
        // «Descartarlos» solo donde la barra lo ofrece: tras un rechazo, lo de la página no es lo guardado.
        var descartar = nota.querySelector('[data-credito-descartar]');
        var deLaBarra = formulario && formulario.querySelector('[data-cfg-descartar]');
        if (descartar) descartar.hidden = !deLaBarra || deLaBarra.hidden;
    }
    document.addEventListener('click', function (e) {
        var abre = e.target instanceof Element && e.target.closest('[data-dialogo-abrir]');
        if (abre) avisarPendientes(document.getElementById(abre.getAttribute('data-dialogo-abrir')));
    });

    // Las ventanas que guardan solo lo suyo ofrecen, con cambios pendientes en la página, guardarlos antes o descartarlos.
    $$('dialog[data-credito-solo]').forEach(function (dialogo) {
        var guardarPagina = dialogo.querySelector('[data-credito-guardar-pagina]');
        var descartar = dialogo.querySelector('[data-credito-descartar]');
        if (guardarPagina) {
            guardarPagina.addEventListener('click', function () {
                // Lo escrito en la ventana no viaja con la página: vuelve a vacío antes de cerrar y enviar. Lo obligatorio de la
                // ventana deja de serlo ya, no en «close» (llega después): si no, el envío se frena en un campo que no se ve.
                $$('[data-obligatorio]', dialogo).forEach(function (c) { c.required = false; });
                $$('input, select, textarea', dialogo).forEach(restaurar);
                dialogo.close();
                formulario.requestSubmit(formulario.querySelector('[data-cfg-barra] button[type="submit"]'));
            });
        }
        if (descartar) {
            descartar.addEventListener('click', function () {
                formulario.reset();
                // La barra se redibuja después del «reset» (configuracion-general.js) y avisa con cfg:restablecido.
                formulario.addEventListener('cfg:restablecido', function () {
                    avisarPendientes(dialogo);
                    var primero = dialogo.querySelector('.erp-dialogo__cuerpo input:not([type="hidden"])');
                    if (primero) primero.focus();
                }, { once: true });
            });
        }
    });

    // ── Recargo por atraso ──
    var atraso = document.getElementById('punitorio-form');
    if (atraso) {
        var hoy = document.getElementById('pun-hoy-comercial').value;
        var fecha = document.getElementById('pun-vigente-desde');
        var motivo = document.getElementById('pun-motivo');
        var salida = document.getElementById('pun-preview-out');
        var porcentaje = document.getElementById('pun-porcentaje');
        var periodo = document.getElementById('pun-periodo');
        var gracia = document.getElementById('pun-gracia');
        var valores = [porcentaje, periodo, gracia];
        var monedas = $$('[data-punitorio-moneda] input[type="radio"]', atraso);
        var turno = 0;
        var confirmado = false;

        var fechaPasada = function () { return fecha.value !== '' && fecha.value < hoy; };

        var revisarMotivo = function () {
            regla(motivo, fechaPasada() && motivo.value.trim() === '' ? 'Escribí el motivo: la fecha ya pasó.' : '');
        };

        // Los importes salen de la misma cuenta que usa el cobro (servidor); acá solo se leen.
        var ejemploAtraso = function () {
            var pedido = ++turno;
            if (valores.some(function (c) { return !c.validity.valid; })) { salida.textContent = ''; return; }
            fetch(atraso.getAttribute('data-url-atraso') + '?porcentaje=' + encodeURIComponent(porcentaje.value) + '&periodoDias=' + encodeURIComponent(periodo.value) + '&diasGracia=' + encodeURIComponent(gracia.value),
                { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
                .then(function (r) { return r.ok ? r.json() : null; })
                .then(function (data) {
                    if (pedido !== turno) return;
                    salida.textContent = '';
                    if (!data) return;
                    var vistos = {};
                    var lista = document.createElement('ul');
                    lista.setAttribute('role', 'list');
                    data.puntos.slice().sort(function (a, b) { return a.dias - b.dias; }).forEach(function (p) {
                        if (p.dias < 1 || vistos[p.dias]) return;
                        vistos[p.dias] = true;
                        var li = document.createElement('li');
                        li.textContent = 'Con ' + p.dias + (p.dias === 1 ? ' día' : ' días') + ' de atraso: ' + (p.importe > 0 ? pesos(p.importe) + ' de recargo' : 'sin recargo');
                        lista.appendChild(li);
                    });
                    var titulo = document.createElement('p');
                    titulo.textContent = 'Ejemplo, una cuota de ' + pesos(data.montoReferencia) + ':';
                    salida.append(titulo, lista);
                })
                .catch(function () { if (pedido === turno) salida.textContent = ''; });
        };

        // Cada moneda tiene su propia historia: se propone lo que rige en la elegida.
        var limiteFecha = function (radio) {
            if (radio.dataset.minima) fecha.min = radio.dataset.minima;
            else fecha.removeAttribute('min');
        };
        monedas.forEach(function (radio) {
            radio.addEventListener('change', function () {
                porcentaje.value = radio.dataset.porcentaje;
                periodo.value = radio.dataset.periodo;
                gracia.value = radio.dataset.gracia;
                limiteFecha(radio);
                fecha.value = radio.dataset.propuesta;
                valores.concat(fecha).forEach(sinError);
                revisarMotivo();
                ejemploAtraso();
            });
        });

        valores.forEach(function (c) { c.addEventListener('input', function () { programar(atraso, ejemploAtraso); }); });
        fecha.addEventListener('input', revisarMotivo);
        motivo.addEventListener('input', revisarMotivo);
        atraso.addEventListener('credito:restablecido', function () {
            monedas.filter(function (r) { return r.checked; }).forEach(limiteFecha);
            revisarMotivo();
            ejemploAtraso();
        });

        // Una fecha pasada cambia el recargo de cuotas que ya estaban vencidas: se confirma. El servidor exige además su permiso.
        atraso.addEventListener('submit', function (e) {
            if (confirmado || !fechaPasada()) return;
            e.preventDefault();
            if (!atraso.checkValidity()) return;
            var dia = fecha.value.split('-').reverse().join('/');
            TheBury.confirmAction('El ' + dia + ' ya pasó: también cambia el recargo de las cuotas vencidas desde esa fecha. No se puede deshacer.', function () {
                confirmado = true;
                atraso.requestSubmit();
                confirmado = false;
            }, { title: 'Usar una fecha pasada', confirmLabel: 'Guardar el recargo', tone: 'primary' });
        });

        revisarMotivo();
        ejemploAtraso();
        // El servidor devolvió este formulario: el diálogo se abre solo (shared-ui.js) y detrás queda su sección.
        if (document.querySelector('#m-punitorio[data-dialogo-al-cargar]')) document.getElementById('s7').open = true;
    }

    // ── Recálculo: una sola operación por vez (vista previa y ejecución son formularios distintos) ──
    var acciones = document.querySelector('[data-cfg-recalculo]');
    if (acciones) {
        var ocupado = document.querySelector('[data-cfg-ocupado]');
        // «Aplicar» llega deshabilitado del servidor hasta que se mira la vista previa: liberar no lo habilita.
        $$('button[type="submit"]:disabled', acciones).forEach(function (b) { b.dataset.cfgSinVistaPrevia = ''; });
        // Misma recuperación que el guard compartido (shared-ui.js): si el envío se corta sin navegar, se rehabilita
        // sin reenviar nada y la persona decide si reintenta (ejecutar vuelve a pedir confirmación).
        var salvaguarda = 0;
        var liberar = function () {
            if (acciones.dataset.enviando !== '1') return;
            window.clearTimeout(salvaguarda);
            delete acciones.dataset.enviando;
            ocupado.textContent = '';
            $$('button[type="submit"]', acciones).forEach(function (b) { b.disabled = 'cfgSinVistaPrevia' in b.dataset; });
        };
        document.addEventListener('submit', function (e) {
            if (!acciones.contains(e.target) || e.defaultPrevented) return; // confirmación pendiente
            if (acciones.dataset.enviando === '1') { e.preventDefault(); return; }
            acciones.dataset.enviando = '1';
            ocupado.textContent = e.target.elements.preview.value === 'true'
                ? 'Calculando qué cambiaría. No cierres la página.'
                : 'Guardando los puntajes nuevos. No cierres la página.';
            window.setTimeout(function () {
                $$('button[type="submit"]', acciones).forEach(function (b) { b.disabled = true; });
            }, 0);
            salvaguarda = window.setTimeout(liberar, 20000);
        });
        window.addEventListener('offline', liberar);
        window.addEventListener('online', liberar);
        window.addEventListener('pageshow', function (e) { if (e.persisted) liberar(); });
    }
})();
