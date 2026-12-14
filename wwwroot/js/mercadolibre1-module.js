/* ===== Módulo Mercado Libre — interacción (rework visual MercadoLibre1) =====
   Portado del standalone. Se quitó el router cliente (lo reemplaza el ruteo
   server-side de ASP.NET) y los renders de datos demo (los reemplaza Razor).
   La navegación es siempre por TABS dentro del shell global del sistema; el
   selector Tabs/Lateral se eliminó. Se conserva: sub-tabs, paneles
   colapsables, selección de modo (sim/real) y selección de filas. */
(function () {
  const $ = (s, c = document) => c.querySelector(s);
  const $$ = (s, c = document) => [...c.querySelectorAll(s)];

  /* ---- navegación del canal: en teléfono la pestaña activa queda a la vista ---- */
  const subnav = $('.ml-subnav'), activa = $('.ml-subnav .tab.active');
  if (subnav && activa) subnav.scrollLeft = activa.offsetLeft - subnav.offsetLeft - 8;

  /* ---- sub-tabs (configuración / listing) ---- */
  // Los formularios de cada pestaña vuelven con redirección: se recuerda la pestaña por ruta (y por #hash).
  function subtabs(tabsSel, attr) {
    const tabs = $$(tabsSel + ' .subtab');
    if (!tabs.length) return;
    const clave = `ml-tab:${location.pathname.toLowerCase()}`;
    function activar(key) {
      tabs.forEach(x => {
        const on = x.dataset[attr] === key;
        x.classList.toggle('active', on);
        x.setAttribute('aria-selected', on ? 'true' : 'false');
        x.tabIndex = on ? 0 : -1;
      });
      $$(`[data-${attr}-panel]`).forEach(p => p.classList.toggle('hide', p.dataset[attr + 'Panel'] !== key));
    }
    tabs.forEach(t => t.addEventListener('click', () => {
      const key = t.dataset[attr];
      activar(key);
      sessionStorage.setItem(clave, key);
      history.replaceState(null, '', '#' + key);
    }));
    const pedida = location.hash.slice(1) || sessionStorage.getItem(clave);
    activar(tabs.some(t => t.dataset[attr] === pedida) ? pedida : tabs[0].dataset[attr]);
  }
  subtabs('#cfgTabs', 'cfg');
  subtabs('#liTabs', 'li');

  /* ---- modo simulación/real (crear) ---- */
  $$('.modebox .opt').forEach(opt => opt.addEventListener('click', () => {
    $$('.modebox .opt').forEach(o => o.classList.toggle('sel', o === opt));
  }));

  /* ---- paneles colapsables (acoplables) ---- */
  const chevSvg = '<svg class="col-chev" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M6 9l6 6 6-6"/></svg>';
  function colapsable(header, contenedor) {
    header.insertAdjacentHTML('beforeend', chevSvg);
    header.setAttribute('role', 'button');
    header.setAttribute('aria-expanded', 'true');
    header.tabIndex = 0;
    const alternar = () => header.setAttribute('aria-expanded', String(!contenedor.classList.toggle('collapsed')));
    header.addEventListener('click', e => { if (!e.target.closest('.chip')) alternar(); });
    header.addEventListener('keydown', e => {
      if (e.key !== 'Enter' && e.key !== ' ') return;
      e.preventDefault();
      alternar();
    });
  }
  $$('.card .subsec').forEach(h => colapsable(h, h.closest('.card')));
  $$('.railcard .rh').forEach(h => colapsable(h, h.closest('.railcard')));

  /* ---- selección de filas (publicaciones / sync) ---- */
  const selCnt = $('#selCnt'), selCnt2 = $('#selCnt2'), selbar = $('#selbar'), syncPrev = $('#syncPrev'), ckAll = $('#ckAll');
  function refreshSel() {
    const cks = $$('.rowck'), on = cks.filter(c => c.checked).length;
    if (selCnt) selCnt.textContent = on;
    if (selCnt2) selCnt2.textContent = on;
    if (syncPrev) syncPrev.disabled = on === 0;
    if (selbar) selbar.classList.toggle('hide', on === 0);
    if (ckAll) {
      ckAll.checked = on === cks.length && on > 0;
      ckAll.indeterminate = on > 0 && on < cks.length;
      ckAll.disabled = cks.length === 0;
    }
  }
  document.addEventListener('change', e => {
    if (e.target.classList && e.target.classList.contains('rowck')) refreshSel();
    if (e.target === ckAll) { $$('.rowck').forEach(c => c.checked = ckAll.checked); refreshSel(); }
  });

  refreshSel();
})();

// Miniaturas de publicaciones: si la imagen no carga (URL caída o bloqueada por la CSP img-src) se muestra un aviso en el
// mismo recuadro en lugar del ícono de imagen rota. Sin excepciones de CSP: las fotos de Mercado Libre se ven solo si la
// política las permite.
(function () {
  'use strict';
  var MINIATURAS = '.imgslot.filled img, .ml-img-thumb img';
  function sinVistaPrevia(img) {
    var slot = img.closest('.imgslot, .ml-img-thumb');
    if (!slot || slot.classList.contains('no-preview')) return;
    slot.classList.add('no-preview');
    if (!slot.title) slot.title = 'No se pudo cargar la imagen';
    img.hidden = true;
    var msg = document.createElement('span');
    msg.className = 'imgslot-msg';
    msg.textContent = 'Sin vista previa';
    slot.appendChild(msg);
  }
  // "error" no burbujea: se escucha en captura. Así alcanza también a las miniaturas que el borrador arma al escribir las URL.
  document.addEventListener('error', function (e) {
    if (e.target instanceof HTMLImageElement && e.target.matches(MINIATURAS)) sinVistaPrevia(e.target);
  }, true);
  // La carga pudo fallar antes de enganchar el listener (el evento ya pasó): se revisa el estado actual.
  document.querySelectorAll(MINIATURAS).forEach(function (img) {
    if (img.complete && img.naturalWidth === 0) sinVistaPrevia(img);
  });
})();
