/**
 * proveedor-product-picker.js
 *
 * Autocomplete + chip picker para asociar productos a un proveedor.
 *
 * Arquitectura:
 *  - La lista queda dentro del panel (un <dialog> modal: lo que está fuera queda inerte y debajo). Es un popover manual, así que
 *    se dibuja en la capa superior, encima del diálogo, y no la recorta el scroll del panel. Lleva la capa canónica .erp-sugerencias.
 *  - Posicionamiento via position:fixed calculado desde getBoundingClientRect
 *  - Model binding via hidden inputs name="ProductosSeleccionados"
 *  - API pública por instancia en containerEl._picker: { preload(ids), reset(), nombres() }
 *
 * Requiere en el HTML:
 *  <script type="application/json" id="productos-picker-data">[...]</script>
 *  con objetos { id, codigo, nombre, marca, categoria, marcaId, categoriaId }
 *
 *  <div class="proveedor-product-picker" data-form-name="ProductosSeleccionados">
 *    <div class="relative">
 *      <input class="picker-search-input" ...>
 *      <div class="picker-dropdown" hidden></div>   ← popover manual (con hidden mientras está cerrada)
 *    </div>
 *    <div class="picker-chips-container"></div>
 *    <p>...<span class="picker-count-number">0</span>...</p>
 *    <div class="picker-hidden-inputs"></div>
 *  </div>
 *
 * Expone: window.ProveedorProductPicker = { init }
 */
const ProveedorProductPicker = (() => {
    let allProducts = [];
    let pickerSeq = 0;
    const conPopover = typeof HTMLElement !== 'undefined' && Object.prototype.hasOwnProperty.call(HTMLElement.prototype, 'popover');

    // ─── Catálogo ───────────────────────────────────────────────────────────────
    function loadCatalog() {
        const el = document.getElementById('productos-picker-data');
        if (!el) return;
        try { allProducts = JSON.parse(el.textContent || '[]'); } catch { allProducts = []; }
    }

    const MAX_RESULTADOS = 25;

    function search(query) {
        const q = query.toLowerCase();
        return allProducts.filter(p =>
            (p.nombre || '').toLowerCase().includes(q) ||
            (p.codigo || '').toLowerCase().includes(q) ||
            (p.marca || '').toLowerCase().includes(q) ||
            (p.categoria || '').toLowerCase().includes(q)
        );
    }

    // ─── Helpers ────────────────────────────────────────────────────────────────
    // Se usa también dentro de atributos: tiene que escapar comillas.
    function escHtml(str) {
        return window.TheBury.escapeHtml(str);
    }

    function productLabel(p) {
        return p.codigo ? `${p.codigo} — ${p.nombre}` : p.nombre;
    }

    // ─── Picker por instancia ────────────────────────────────────────────────────
    function initPicker(containerEl) {
        const formName = containerEl.dataset.formName || 'ProductosSeleccionados';
        const searchInput = containerEl.querySelector('.picker-search-input');
        const dropdownEl  = containerEl.querySelector('.picker-dropdown');
        const chipsEl     = containerEl.querySelector('.picker-chips-container');
        const hiddenEl    = containerEl.querySelector('.picker-hidden-inputs');
        const countEl     = containerEl.querySelector('.picker-count-number');

        if (!searchInput || !dropdownEl) return;

        // La lista se arma dentro de su capa, que no sale del panel (PRV-11): mudada a <body> quedaba detrás del <dialog> modal.
        const resultsList = document.createElement('ul');
        resultsList.className = 'picker-lista';
        dropdownEl.appendChild(resultsList);

        // Semántica de autocompletado (combobox + listbox) para lectores de pantalla y teclado.
        pickerSeq += 1;
        const listId = `picker-listbox-${pickerSeq}`;
        let activeIndex = -1;
        resultsList.id = listId;
        resultsList.setAttribute('role', 'listbox');
        searchInput.setAttribute('role', 'combobox');
        searchInput.setAttribute('aria-autocomplete', 'list');
        searchInput.setAttribute('aria-expanded', 'false');
        searchInput.setAttribute('aria-controls', listId);

        // El aspecto es el de la capa canónica (.erp-sugerencias). Por script solo la ubicación: un popover abre centrado
        // (inset 0 y margin auto) y la lista va pegada al buscador.
        dropdownEl.classList.add('erp-sugerencias');
        if (conPopover) dropdownEl.setAttribute('popover', 'manual');
        Object.assign(dropdownEl.style, { position: 'fixed', inset: 'auto', margin: '0', minWidth: '280px' });
        // El clic en una opción no le saca el foco al buscador: la lista no se cierra antes de elegir.
        dropdownEl.addEventListener('mousedown', e => e.preventDefault());

        // ── Estado ──────────────────────────────────────────────────────────────
        let selectedIds = new Set();

        // ── Posicionamiento ──────────────────────────────────────────────────────
        // Si debajo del buscador no entra la lista, se abre hacia arriba; en ambos casos su alto se limita
        // al espacio visible para que ningún resultado quede fuera de la ventana.
        function positionDropdown() {
            const rect = searchInput.getBoundingClientRect();
            const separacion = 6;
            const margen = 8;
            const debajo = window.innerHeight - rect.bottom - separacion - margen;
            const encima = rect.top - separacion - margen;
            const arriba = debajo < 256 && encima > debajo;
            resultsList.style.maxHeight = Math.max(96, Math.min(256, arriba ? encima : debajo)) + 'px';
            dropdownEl.style.top    = arriba ? 'auto' : (rect.bottom + separacion) + 'px';
            dropdownEl.style.bottom = arriba ? (window.innerHeight - rect.top + separacion) + 'px' : 'auto';
            dropdownEl.style.left   = rect.left + 'px';
            dropdownEl.style.width  = rect.width + 'px';
        }

        // ── Dropdown open/close ──────────────────────────────────────────────────
        function openDropdown() {
            dropdownEl.hidden = false;
            if (conPopover && !dropdownEl.matches(':popover-open')) {
                try { dropdownEl.showPopover(); } catch { /* fuera del documento: queda cerrada */ }
            }
            positionDropdown();
            searchInput.setAttribute('aria-expanded', 'true');
        }

        function closeDropdown() {
            dropdownEl.hidden = true;
            if (conPopover && dropdownEl.matches(':popover-open')) dropdownEl.hidePopover();
            resultsList.innerHTML = '';
            activeIndex = -1;
            searchInput.setAttribute('aria-expanded', 'false');
            searchInput.removeAttribute('aria-activedescendant');
        }

        // Al hacer scroll en el cuerpo del panel (el navegador lo hace solo para mostrar el input al
        // escribir) o cambiar el tamaño de la ventana, la lista sigue al input; se cierra solo si el input
        // quedó fuera de la vista. Cerrarla siempre cortaba la búsqueda a mitad de tipeo.
        function followInput() {
            if (dropdownEl.hidden) return;
            const rect = searchInput.getBoundingClientRect();
            const bounds = (modalScrollEl || document.documentElement).getBoundingClientRect();
            if (rect.bottom < bounds.top || rect.top > bounds.bottom) {
                closeDropdown();
                return;
            }
            positionDropdown();
        }

        const modalScrollEl = containerEl.closest('.prov-drawer__body, .overflow-y-auto');
        if (modalScrollEl) {
            modalScrollEl.addEventListener('scroll', followInput, { passive: true });
        }
        window.addEventListener('resize', followInput, { passive: true });
        // Al cerrarse el panel la lista no queda abierta en la capa superior.
        const dialogo = containerEl.closest('dialog');
        if (dialogo) dialogo.addEventListener('close', closeDropdown);

        // ── Sincronización de estado ─────────────────────────────────────────────
        function syncHiddenInputs() {
            hiddenEl.innerHTML = '';
            selectedIds.forEach(id => {
                const input = document.createElement('input');
                input.type  = 'hidden';
                input.name  = formName;
                input.value = id;
                hiddenEl.appendChild(input);
            });
            if (countEl) countEl.textContent = selectedIds.size;
            const labelEl = containerEl.querySelector('.picker-count-label');
            if (labelEl) labelEl.textContent = selectedIds.size === 1 ? 'producto seleccionado' : 'productos seleccionados';
            // Avisa al formulario (el resumen del plegable «Qué le compramos» cuenta los productos elegidos).
            hiddenEl.dispatchEvent(new Event('change', { bubbles: true }));
        }

        function getSelectedProducts() {
            return allProducts.filter(p => selectedIds.has(p.id));
        }

        // ── Chips ────────────────────────────────────────────────────────────────
        function renderChips() {
            chipsEl.innerHTML = '';
            getSelectedProducts().forEach(p => {
                const chip = document.createElement('span');
                // El botón para quitarlo mide 40 px: se puede tocar sin acertarle a una cruz chiquita.
                chip.className = 'picker-chip';
                chip.innerHTML =
                    `<span class="picker-chip__texto">${escHtml(productLabel(p))}</span>` +
                    `<button type="button" class="picker-chip-remove" data-id="${p.id}" aria-label="Quitar ${escHtml(p.nombre)}">` +
                    `<span class="material-symbols-outlined" aria-hidden="true">close</span></button>`;
                chipsEl.appendChild(chip);
            });

            chipsEl.querySelectorAll('.picker-chip-remove').forEach(btn => {
                btn.addEventListener('click', () => {
                    selectedIds.delete(parseInt(btn.dataset.id, 10));
                    renderChips();
                    syncHiddenInputs();
                    // El botón desaparece con el chip: el foco vuelve al buscador y no se pierde al principio de la página.
                    searchInput.focus();
                });
            });
        }

        // ── Selección de producto ────────────────────────────────────────────────
        // Elegir un producto marca también su marca y su categoría (siguen siendo editables):
        // sin esto el proveedor queda con el producto "suelto" y sin esas asociaciones.
        function marcarAsociacionesDelProducto(product) {
            const form = containerEl.closest('form');
            if (!form) return;
            const agregadas = [];
            [['MarcasSeleccionadas', product.marcaId], ['CategoriasSeleccionadas', product.categoriaId]].forEach(([name, id]) => {
                if (!id) return;
                const checkbox = form.querySelector(`input[type="checkbox"][name="${name}"][value="${id}"]`);
                if (checkbox && !checkbox.checked) {
                    checkbox.checked = true;
                    checkbox.dispatchEvent(new Event('change', { bubbles: true }));
                    revelarEnLista(checkbox);
                    agregadas.push(name === 'MarcasSeleccionadas' ? `la marca ${product.marca}` : `la categoría ${product.categoria}`);
                }
            });
            mostrarAvisoAsociaciones(agregadas);
        }

        // La lista de marcas/categorías tiene scroll propio: lo recién tildado se acerca a la vista
        // (solo el scroll interno de la lista, sin mover el drawer).
        function revelarEnLista(checkbox) {
            const list = checkbox.closest('.prov-check-list');
            if (!list) return;
            const l = list.getBoundingClientRect();
            const c = checkbox.getBoundingClientRect();
            if (c.top < l.top || c.bottom > l.bottom) list.scrollTop += c.top - l.top - 8;
        }

        // Los tildes automáticos se anuncian: sin aviso el usuario no sabe que cambió algo fuera del picker.
        function mostrarAvisoAsociaciones(agregadas) {
            let note = containerEl.querySelector('.picker-auto-note');
            if (!agregadas.length) {
                if (note) note.textContent = '';
                return;
            }
            if (!note) {
                note = document.createElement('p');
                note.className = 'picker-auto-note';
                note.setAttribute('role', 'status');
                note.setAttribute('aria-live', 'polite');
                chipsEl.insertAdjacentElement('afterend', note);
            }
            note.textContent = `También se marcó ${agregadas.join(' y ')} en las listas de abajo; podés destildar lo que no corresponda.`;
        }

        function selectProduct(product) {
            selectedIds.add(product.id);
            marcarAsociacionesDelProducto(product);
            renderChips();
            syncHiddenInputs();
            closeDropdown();
            searchInput.value = '';
            searchInput.focus();
        }

        // ── Renderizado de resultados ────────────────────────────────────────────
        function renderResults(todos) {
            resultsList.innerHTML = '';
            activeIndex = -1;
            searchInput.removeAttribute('aria-activedescendant');
            const results = todos.slice(0, MAX_RESULTADOS);

            if (results.length === 0) {
                const li = document.createElement('li');
                li.className = 'picker-lista__aviso';
                li.setAttribute('role', 'presentation');
                li.textContent = 'Sin resultados para esta búsqueda';
                resultsList.appendChild(li);
                return;
            }

            results.forEach((p, idx) => {
                const isSelected = selectedIds.has(p.id);
                const li = document.createElement('li');
                li.id = `${listId}-opt-${idx}`;
                li.setAttribute('role', 'option');
                li.setAttribute('aria-selected', 'false');
                if (isSelected) li.setAttribute('aria-disabled', 'true');
                li.className = isSelected ? 'picker-opcion picker-opcion--elegida' : 'picker-opcion';

                const meta = [p.marca, p.categoria].filter(Boolean).join(' · ');

                li.innerHTML =
                    `<span class="picker-opcion__texto">` +
                    `<span class="picker-opcion__nombre">${escHtml(productLabel(p))}</span>` +
                    (meta ? `<span class="picker-opcion__dato">${escHtml(meta)}</span>` : '') +
                    `</span>` +
                    `<span class="material-symbols-outlined picker-opcion__icono" aria-hidden="true">${isSelected ? 'check_circle' : 'add_circle'}</span>`;

                if (!isSelected) {
                    li.dataset.selectable = '1';
                    li._product = p;
                    li.addEventListener('click', () => selectProduct(p));
                }
                resultsList.appendChild(li);
            });

            // El corte tiene que ser visible: sin esto parece que el producto buscado no existe.
            if (todos.length > MAX_RESULTADOS) {
                const aviso = document.createElement('li');
                aviso.className = 'picker-lista__aviso';
                aviso.setAttribute('role', 'presentation');
                aviso.textContent = `Mostrando ${MAX_RESULTADOS} de ${todos.length}. Escribí más para acotar la búsqueda.`;
                resultsList.appendChild(aviso);
            }
        }

        // ── Eventos del input ────────────────────────────────────────────────────
        searchInput.addEventListener('input', () => {
            const q = searchInput.value.trim();
            if (q.length === 0) { closeDropdown(); return; }
            renderResults(search(q));
            openDropdown();
        });

        function opcionesSeleccionables() {
            return Array.from(resultsList.querySelectorAll('li[data-selectable]'));
        }

        function setActive(i) {
            const items = opcionesSeleccionables();
            if (!items.length) return;
            activeIndex = (i + items.length) % items.length;
            items.forEach((li, idx) => {
                const on = idx === activeIndex;
                // El resaltado lo da el CSS con aria-selected (proveedor-panel.css).
                li.setAttribute('aria-selected', on ? 'true' : 'false');
            });
            searchInput.setAttribute('aria-activedescendant', items[activeIndex].id);
            items[activeIndex].scrollIntoView({ block: 'nearest' });
        }

        searchInput.addEventListener('keydown', e => {
            if (e.key === 'Escape') {
                // Con la lista abierta, Esc cierra solo la lista y conserva lo escrito: no llega al panel (stopPropagation) ni
                // al cierre nativo del <dialog> (preventDefault). Con la lista cerrada, Esc sigue al panel.
                if (dropdownEl.hidden) return;
                e.preventDefault();
                e.stopPropagation();
                closeDropdown();
                return;
            }
            if (dropdownEl.hidden) return;
            if (e.key === 'ArrowDown') { e.preventDefault(); setActive(activeIndex + 1); }
            else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(activeIndex - 1); }
            else if (e.key === 'Enter') {
                // Con la lista abierta Enter elige (no envía el formulario del drawer).
                e.preventDefault();
                const items = opcionesSeleccionables();
                const target = items[activeIndex] || items[0];
                if (target && target._product) selectProduct(target._product);
            }
        });

        // Al salir del buscador con Tab (o Mayús+Tab) la lista se cierra: si no, quedaba abierta sobre los botones del
        // drawer («Guardar cambios»). Sin destino de foco (clic en una opción, que no es enfocable, o en la página) decide
        // el clic afuera de abajo, para no cerrar la lista antes de que se elija la opción.
        searchInput.addEventListener('focusout', e => {
            if (dropdownEl.hidden || !e.relatedTarget || dropdownEl.contains(e.relatedTarget)) return;
            closeDropdown();
        });

        // Cerrar al click fuera
        document.addEventListener('click', e => {
            if (!containerEl.contains(e.target) && !dropdownEl.contains(e.target)) {
                closeDropdown();
            }
        });

        // ── API pública por instancia ────────────────────────────────────────────
        containerEl._picker = {
            preload(ids) {
                selectedIds = new Set((ids || []).map(Number).filter(n => !isNaN(n)));
                mostrarAvisoAsociaciones([]);
                renderChips();
                syncHiddenInputs();
            },
            reset() {
                selectedIds = new Set();
                mostrarAvisoAsociaciones([]);
                renderChips();
                syncHiddenInputs();
                searchInput.value = '';
                closeDropdown();
            },
            // Los nombres de lo elegido, en el orden del catálogo (el resumen del plegable «Qué le compramos»).
            nombres() {
                return getSelectedProducts().map(p => p.nombre);
            }
        };

        // Estado inicial vacío
        renderChips();
        syncHiddenInputs();
    }

    // ─── Entrada pública ─────────────────────────────────────────────────────────
    function init() {
        loadCatalog();
        document.querySelectorAll('.proveedor-product-picker').forEach(initPicker);
    }

    window.ProveedorProductPicker = { init };
    return { init };
})();
