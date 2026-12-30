/**
 * cliente-index.js — Lógica del índice de clientes.
 * Mantiene el modal AJAX de límites, feedback inline y los clientes marcados. La búsqueda en vivo es erp-listado.js.
 */
(function () {
    'use strict';

    var modalContainer = document.getElementById('limitesModalContainer');
    var feedbackSlot = document.getElementById('clienteIndexFeedback');

    // «Mostrar» (Más filtros) dice cuántos activos e inactivos tiene la búsqueda: al buscar sin recargar, la región nueva trae
    // las cantidades (data-conteo-* de _ClientesResultados).
    document.addEventListener('listado:resultados', function () {
        var region = document.getElementById('clientes-resultados');
        if (!region) return;
        document.querySelectorAll('#cliente-filter-estado option[data-cliente-conteo]').forEach(function (opcion) {
            var valor = region.getAttribute('data-conteo-' + opcion.getAttribute('data-cliente-conteo'));
            if (valor === null) return;
            opcion.textContent = opcion.getAttribute('data-texto') + ' (' + Number(valor).toLocaleString('es-AR') + ')';
        });
    });

    function clearFeedback() {
        if (!feedbackSlot) return;
        feedbackSlot.hidden = true;
        feedbackSlot.className = 'hidden rounded-xl border px-4 py-3 text-sm font-semibold';
        feedbackSlot.textContent = '';
    }

    function showFeedback(message, tone) {
        if (!feedbackSlot) return;
        clearFeedback();

        var toneClass = tone === 'success'
            ? 'border-emerald-500/20 bg-emerald-500/10 text-emerald-600 dark:text-emerald-400'
            : 'border-red-500/20 bg-red-500/10 text-red-500';

        feedbackSlot.hidden = false;
        feedbackSlot.className = 'rounded-xl border px-4 py-3 text-sm font-semibold ' + toneClass;
        feedbackSlot.textContent = message;
    }

    function closeLimitesModal() {
        if (modalContainer) {
            modalContainer.innerHTML = '';
        }
    }

    function bindFormSubmit() {
        var form = document.getElementById('formLimites');
        if (!form || form.dataset.bound === 'true') return;

        form.dataset.bound = 'true';
        form.addEventListener('submit', function (e) {
            e.preventDefault();

            var btn = document.getElementById('btnGuardarLimites');
            var errDiv = document.getElementById('limitesErrores');
            var okDiv = document.getElementById('limitesExito');
            var originalButtonHtml = btn ? btn.innerHTML : '';

            if (btn) {
                btn.disabled = true;
                btn.textContent = 'Guardando...';
            }
            if (errDiv) errDiv.classList.add('hidden');
            if (okDiv) okDiv.classList.add('hidden');

            fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                credentials: 'same-origin'
            })
                .then(function (res) {
                    return res.json();
                })
                .then(function (data) {
                    if (data.ok) {
                        if (okDiv) {
                            okDiv.textContent = data.mensaje || 'Configuración guardada.';
                            okDiv.classList.remove('hidden');
                        }
                        window.setTimeout(function () {
                            closeLimitesModal();
                            showFeedback(data.mensaje || 'Configuración guardada.', 'success');
                        }, 1200);
                        return;
                    }

                    if (errDiv && Array.isArray(data.errores) && data.errores.length > 0) {
                        errDiv.innerText = data.errores.join('\n');
                        errDiv.classList.remove('hidden');
                    }
                })
                .catch(function () {
                    if (errDiv) {
                        errDiv.textContent = 'Error de red al guardar.';
                        errDiv.classList.remove('hidden');
                    }
                })
                .finally(function () {
                    if (btn) {
                        btn.disabled = false;
                        btn.innerHTML = originalButtonHtml;
                    }
                });
        });
    }

    function openLimitesModal() {
        clearFeedback();
        if (!modalContainer) return;

        modalContainer.innerHTML = '<div class="fixed inset-0 z-50 flex items-center justify-center bg-background-dark/80 p-4 backdrop-blur-sm"><div class="rounded-lg bg-slate-900/90 px-4 py-3 text-sm font-semibold text-white shadow-lg">Cargando configuración...</div></div>';

        fetch('/Cliente/LimitesPorPuntajePartial', { credentials: 'same-origin' })
            .then(function (res) {
                if (!res.ok) {
                    throw new Error('Error ' + res.status);
                }
                return res.text();
            })
            .then(function (html) {
                modalContainer.innerHTML = html;
                bindFormSubmit();
            })
            .catch(function (err) {
                closeLimitesModal();
                showFeedback('No se pudo cargar la configuración. ' + err.message, 'error');
            });
    }

    // El menú «Más» de cada fila es un .erp-menu[popover]: lo abre, ubica y cierra el navegador con shared-ui.js.
    document.addEventListener('click', function (event) {
        if (event.target.closest('[data-cliente-open-limites]')) {
            event.preventDefault();
            openLimitesModal();
            return;
        }

        if (event.target.closest('[data-cliente-close-limites-modal]')) {
            event.preventDefault();
            closeLimitesModal();
            return;
        }

        var modal = document.getElementById('limitesModal');
        if (modal && event.target === modal) {
            closeLimitesModal();
        }
    });

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape' && document.getElementById('limitesModal')) {
            // Durante un recorrido de ayuda (erp-recorrido.js), Esc cierra el recorrido y deja la ventana abierta.
            if (document.documentElement.hasAttribute('data-erp-recorrido')) return;
            closeLimitesModal();
        }
    });

    // ── Clientes marcados ──
    // La marca se guarda en sessionStorage: se conserva al cambiar de página, de búsqueda o de filtro y se borra al cerrar la
    // pestaña o después de desactivar, reactivar o dar de baja. Por cliente se guarda si estaba activo («a») o inactivo («i»),
    // para ofrecer solo la acción que cambia algo. Los ids viajan en un solo campo; el servidor vuelve a controlar todo.
    var marcadosForm = document.querySelector('[data-cliente-marcados]');
    if (marcadosForm) {
        initMarcados(marcadosForm);
    }

    function initMarcados(form) {
        var CLAVE = 'theburyproject.clientes.marcados';
        var MAXIMO_ACCION = 500; // IdsMarcados.MaximoAccion: con más, el servidor no cambia nada y pide repetirlo por partes
        var idsInput = form.querySelector('[data-cliente-marcados-ids]');
        var totalEl = form.querySelector('[data-cliente-marcados-total]');
        var fueraEl = form.querySelector('[data-cliente-marcados-fuera]');
        var desactivar = form.querySelector('[data-cliente-marcados-accion="desactivar"]');
        var reactivar = form.querySelector('[data-cliente-marcados-accion="reactivar"]');
        var baja = form.querySelector('[data-cliente-marcados-accion="baja"]');
        var anuncio = document.querySelector('[data-cliente-marcados-anuncio]');
        var marcados = leer();

        function leer() {
            var limpio = {};
            try {
                var guardado = JSON.parse(window.sessionStorage.getItem(CLAVE) || '{}');
                if (guardado && typeof guardado === 'object' && !Array.isArray(guardado)) {
                    Object.keys(guardado).forEach(function (id) {
                        if (/^[1-9][0-9]{0,9}$/.test(id) && (guardado[id] === 'a' || guardado[id] === 'i')) {
                            limpio[id] = guardado[id];
                        }
                    });
                }
            } catch (e) {
                // Guardado ilegible: se empieza sin marcas.
            }
            return limpio;
        }

        function guardar() {
            try {
                if (Object.keys(marcados).length > 0) {
                    window.sessionStorage.setItem(CLAVE, JSON.stringify(marcados));
                } else {
                    window.sessionStorage.removeItem(CLAVE);
                }
            } catch (e) {
                // Sin almacenamiento disponible: la marca dura solo mientras se vea esta página.
            }
        }

        function casillas() {
            return Array.prototype.slice.call(document.querySelectorAll('[data-cliente-marca]'));
        }

        // Ids de esta página, sin repetir.
        function idsDeLaPagina() {
            var ids = [];
            casillas().forEach(function (c) {
                if (ids.indexOf(c.value) === -1) ids.push(c.value);
            });
            return ids;
        }

        function estadoDe(casilla) {
            return casilla.getAttribute('data-estado') === 'inactivo' ? 'i' : 'a';
        }

        function numero(n) {
            return n.toLocaleString('es-AR');
        }

        function clientes(n) {
            return n === 1 ? '1 cliente' : numero(n) + ' clientes';
        }

        // Cada confirmación dice la consecuencia (ERP-UI-STANDARD §8 bis). Lo que hace cada acción en el servidor:
        // desactivar y reactivar cambian «Cliente activo» (un inactivo no inicia ventas, cotizaciones ni créditos; los
        // cobros siguen); la baja es lógica, sin vuelta atrás desde el sistema, y se rechaza con créditos o cuotas pendientes.
        function mensajeDesactivar(n, resto) {
            return (n === 1
                ? 'Se va a desactivar 1 cliente. Deja de verse en el listado (se ve eligiendo «Inactivos» en Estado) y no se le pueden hacer ventas, cotizaciones ni créditos nuevos; sus cobros siguen igual. Se puede reactivar cuando quieras.'
                : 'Se van a desactivar ' + numero(n) + ' clientes. Dejan de verse en el listado (se ven eligiendo «Inactivos» en Estado) y no se les pueden hacer ventas, cotizaciones ni créditos nuevos; sus cobros siguen igual. Se pueden reactivar cuando quieras.')
                + (resto === 0 ? '' : resto === 1 ? ' El otro marcado ya está inactivo.' : ' Los otros ' + numero(resto) + ' marcados ya están inactivos.');
        }

        function mensajeReactivar(n, resto) {
            return (n === 1
                ? 'Se va a reactivar 1 cliente: vuelve a verse en el listado de activos y se le puede volver a vender.'
                : 'Se van a reactivar ' + numero(n) + ' clientes: vuelven a verse en el listado de activos y se les puede volver a vender.')
                + (resto === 0 ? '' : resto === 1 ? ' El otro marcado ya está activo.' : ' Los otros ' + numero(resto) + ' marcados ya están activos.');
        }

        function mensajeBaja(n) {
            return (n === 1
                ? 'Se va a dar de baja 1 cliente. No se puede deshacer: deja de aparecer en el listado, también entre los inactivos, y no se puede reactivar. '
                : 'Se van a dar de baja ' + numero(n) + ' clientes. No se puede deshacer: dejan de aparecer en el listado, también entre los inactivos, y no se pueden reactivar. ')
                + 'Se conserva su historial (créditos, ventas y documentos). '
                + 'Los que tengan créditos vigentes o cuotas pendientes no se dan de baja: al terminar se dice cuáles.';
        }

        // Título con la acción y la cantidad, y el botón que repite el verbo.
        function confirmacion(boton, mensaje, titulo, etiqueta) {
            boton.setAttribute('data-confirm', mensaje);
            boton.setAttribute('data-confirm-title', titulo);
            boton.setAttribute('data-confirm-label', etiqueta);
        }

        function aQuienes(n) {
            return n === 1 ? 'al cliente' : 'a los ' + numero(n);
        }

        function actualizar(anunciar) {
            var ids = Object.keys(marcados);
            var total = ids.length;
            var pagina = idsDeLaPagina();
            var enPagina = pagina.filter(function (id) { return marcados[id]; }).length;
            var fuera = total - enPagina;
            var activos = ids.filter(function (id) { return marcados[id] === 'a'; }).length;

            casillas().forEach(function (c) {
                c.checked = !!marcados[c.value];
            });
            document.querySelectorAll('[data-cliente-marcar-pagina]').forEach(function (c) {
                c.checked = pagina.length > 0 && enPagina === pagina.length;
                c.indeterminate = enPagina > 0 && enPagina < pagina.length;
                c.disabled = pagina.length === 0;
            });

            form.hidden = total === 0;
            if (idsInput) idsInput.value = ids.join(',');
            if (totalEl) totalEl.textContent = clientes(total) + (total === 1 ? ' marcado' : ' marcados');
            if (fueraEl) {
                fueraEl.textContent = fuera === 0 ? ''
                    : enPagina === 0 ? '(ninguno en esta página)'
                    : '(' + numero(fuera) + ' fuera de esta página)';
            }
            if (desactivar) {
                desactivar.hidden = activos === 0;
                confirmacion(desactivar, mensajeDesactivar(activos, total - activos),
                    'Desactivar ' + clientes(activos), 'Sí, desactivar ' + aQuienes(activos));
            }
            if (reactivar) {
                reactivar.hidden = activos === total;
                confirmacion(reactivar, mensajeReactivar(total - activos, activos),
                    'Reactivar ' + clientes(total - activos), 'Sí, reactivar ' + aQuienes(total - activos));
            }
            if (baja) {
                confirmacion(baja, mensajeBaja(total), 'Dar de baja ' + clientes(total), 'Sí, dar de baja ' + aQuienes(total));
            }
            if (anunciar && anuncio) {
                anuncio.textContent = total === 0 ? 'No hay clientes marcados' : totalEl.textContent;
            }
        }

        // Los marcados que se ven en esta página toman el estado que muestra la página (pudo cambiar desde que se marcaron).
        function sincronizar() {
            casillas().forEach(function (c) {
                if (marcados[c.value]) marcados[c.value] = estadoDe(c);
            });
            guardar();
            actualizar(false);
        }
        sincronizar();

        // La búsqueda en vivo cambió la tabla y la dirección: las casillas nuevas toman la marca y las acciones vuelven a esta lista.
        var vuelta = form.querySelector('input[name="returnUrl"]');
        document.addEventListener('listado:resultados', function () {
            if (vuelta) vuelta.value = window.location.pathname + window.location.search;
            sincronizar();
        });

        document.addEventListener('change', function (event) {
            var casilla = event.target.closest('[data-cliente-marca]');
            if (casilla) {
                if (casilla.checked) {
                    marcados[casilla.value] = estadoDe(casilla);
                } else {
                    delete marcados[casilla.value];
                }
                guardar();
                actualizar(true);
                return;
            }

            var pagina = event.target.closest('[data-cliente-marcar-pagina]');
            if (pagina) {
                var marcar = pagina.checked;
                casillas().forEach(function (c) {
                    if (marcar) {
                        marcados[c.value] = estadoDe(c);
                    } else {
                        delete marcados[c.value];
                    }
                });
                guardar();
                actualizar(true);
            }
        });

        form.querySelector('[data-cliente-marcados-quitar]').addEventListener('click', function () {
            marcados = {};
            guardar();
            actualizar(true);
            // La barra se oculta: el foco pasa a la primera casilla que se ve (la de la página, o la primera fila).
            var visibles = Array.prototype.filter.call(
                document.querySelectorAll('[data-cliente-marcar-pagina]:not(:disabled), [data-cliente-marca]'),
                function (c) { return c.offsetParent !== null; });
            if (visibles.length > 0) visibles[0].focus();
        });

        // Desactivar, reactivar y dar de baja vuelven a esta página con el resultado: la marca ya cumplió. Exportar la conserva, y
        // también se conserva si pasan del máximo (el servidor no hace nada y pide quitar marcas). Corre después de la confirmación
        // (csp-actions.js frena el click hasta que se acepta).
        form.addEventListener('submit', function (event) {
            if (event.defaultPrevented) return;
            if (event.submitter && event.submitter.hasAttribute('data-cliente-marcados-accion')
                && Object.keys(marcados).length <= MAXIMO_ACCION) {
                marcados = {};
                guardar();
            }
        });
    }

    if (window.TheBury && typeof window.TheBury.autoDismissToasts === 'function') {
        window.TheBury.autoDismissToasts();
    }
})();
