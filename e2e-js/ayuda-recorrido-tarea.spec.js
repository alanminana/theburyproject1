// @ts-check
/**
 * «Mostrame cómo hacerlo»: recorridos de tarea (erp-recorrido.js sobre Driver.js) y la lista «¿Qué querés hacer?» del diálogo de una
 * pantalla (erp-ayuda.js). El recorrido acompaña al usuario: avanza cuando toca lo señalado, espera la ventana que llega del servidor, le
 * deja escribir, salta lo opcional que no está, nunca envía el formulario, y Esc cierra el recorrido sin cerrar la ventana de Seguridad
 * (seguridad-module.js) ni perder lo escrito. Si falta un paso obligatorio avisa y termina; si pasa a otra página, sigue allá.
 *
 * Sin app ni base: el JS y el CSS reales sobre páginas con el mismo contrato que Views/Shared/_AyudaGeneral.cshtml (JSON de recorridos) y
 * Views/Ayuda/_DialogoGuias.cshtml (lista); el primer test comprueba que las vistas lo siguen cumpliendo.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js ayuda-recorrido-tarea
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const archivo = (rel) => path.join(__dirname, '..', rel);

const paso = (ancla, titulo, texto, accion = 'mirar', extra = {}) => ({ ancla, titulo, texto, accion, opcional: false, aqui: true, ...extra });

const CREAR = {
    clave: 'crear', titulo: 'Crear un usuario', introduccion: 'Te acompaño mientras lo cargás.', tarea: true, guia: '/Ayuda/Guia/crear',
    pasos: [
        paso('#btn-nuevo', 'Abrí el formulario', 'Tocá «Nuevo usuario».', 'tocar'),
        paso('#campo-usuario', 'El usuario', 'Escribí el nombre con el que va a entrar.', 'completar'),
        paso('#solo-con-permiso', 'Roles', 'Solo con permiso.', 'mirar', { opcional: true }),
        paso('#m-guardar', 'Guardar', 'Cuando esté todo, tocá «Guardar Usuario». El recorrido termina acá.'),
    ],
};
const FALTA = {
    clave: 'falta', titulo: 'Tarea con un paso que no está', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/falta',
    pasos: [paso('#btn-nuevo', 'Abrí el formulario', 'Tocá «Nuevo usuario».', 'tocar'), paso('#no-existe', 'Algo que falta', 'No aparece.', 'completar')],
};
// Trabaja sobre algo ya cargado: el aviso dice qué tiene que haber y ofrece el recorrido que lo crea.
const CON_REQUISITO = {
    ...FALTA, clave: 'con-requisito', titulo: 'Bloquear un usuario cargado',
    requisito: { que: 'al menos un usuario cargado', recorrido: { titulo: 'Crear un usuario', url: '/?recorrido=crear' } },
};
const editar = (enEstaPagina) => ({
    clave: 'editar', titulo: 'Editar un usuario', introduccion: 'De la lista a la edición.', tarea: true, guia: '/Ayuda/Guia/editar',
    pasos: [
        paso('#enlace-editar', 'Elegí el usuario', 'Tocá «Editar».', 'tocar', { aqui: enEstaPagina === 1 }),
        paso('#campo-editar', 'En la edición', 'Acá cambiás los datos.', 'mirar', { aqui: enEstaPagina === 2 }),
    ],
});

// Dos pestañas de la misma pantalla (misma acción, otra página): el paso «tocar» es un enlace marcado con «navega».
const PESTANAS = {
    clave: 'pestanas', titulo: 'Asignar permisos', introduccion: 'De la lista de roles a sus permisos.', tarea: true, guia: '/Ayuda/Guia/pestanas',
    pasos: [
        paso('#enlace-b', 'Elegí el rol', 'Tocá «Permisos».', 'tocar', { navega: true }),
        paso('#campo-b', 'Los permisos', 'Marcá lo que puede hacer.', 'completar'),
    ],
};
// Una lista filtrada: la fila oculta queda antes que la visible y las dos tienen la misma ancla.
const FILAS = {
    clave: 'filas', titulo: 'Bloquear un usuario', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/filas',
    pasos: [paso('[data-fila-bloquear]', 'Abrí la ventana', 'Tocá «Bloquear» (el candado) en su fila. Si no está, la cuenta ya está bloqueada o dada de baja.', 'tocar'), paso('#btn-nuevo', 'Listo', 'Fin.')],
};
// Una lista con varias filas que sirven («Ver» en cada una, otra acción al lado): el recorrido resalta la lista y deja elegir la fila. Solo el
// detalle de la venta 2 tiene «Anular»: elegir otra lleva al aviso de que se pruebe con otra fila.
const elegir = (enEstaPagina) => ({
    clave: 'elegir', titulo: 'Anular una venta', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/elegir',
    requisito: { que: 'una venta confirmada' },
    pasos: [
        paso('[data-fila-ver]', 'Elegí la venta', 'Tocá «Ver» en su fila.', 'tocar', { aqui: enEstaPagina === 1 }),
        paso('#detalle-anular', 'Anular', 'Tocá «Anular».', 'mirar', { aqui: enEstaPagina === 2 }),
    ],
});
// Un bloque plegado (<details>) con un campo adentro, como «Anular anticipo»: el campo no se ve hasta que se abre.
const PLEGADO = {
    clave: 'plegado', titulo: 'Anular un anticipo', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/plegado',
    pasos: [paso('#det-resumen', 'Anular', 'Tocá «Anular anticipo».', 'tocar'), paso('#det-motivo', 'El motivo', 'Escribí el motivo.', 'completar')],
};
// Una lista de tarjetas sin tr/li/article (los documentos de una operación): cada «Más acciones» en su tarjeta, y lo de adentro, plegado.
const TARJETAS = {
    clave: 'tarjetas', titulo: 'Regenerar un documento', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/tarjetas',
    pasos: [paso('[data-doc-mas]', 'Más acciones', 'Tocá «Más acciones» en el documento.', 'tocar'), paso('[data-doc-regenerar]', 'Regenerar', 'Acá lo regenerás.')],
};
// El mismo botón arriba y abajo de un formulario: no es una lista, se señala el primero.
const COPIAS = {
    clave: 'copias', titulo: 'Crear', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/copias',
    pasos: [paso('[data-copia]', 'Nuevo', 'Tocá «Nuevo».', 'tocar'), paso('#btn-ayuda', 'Listo', 'Fin.')],
};
// Una barra de pestañas con la misma ancla en dos pestañas: no es una lista para elegir.
const PESTANAS_BARRA = {
    clave: 'pestanas-barra', titulo: 'Ir a Conexión', introduccion: 'Prueba.', tarea: true, guia: '/Ayuda/Guia/pestanas-barra',
    pasos: [paso('[data-pestana]', 'Conexión', 'Tocá «Conexión», arriba.', 'tocar'), paso('#btn-ayuda', 'Listo', 'Fin.')],
};
const PANTALLA_PLEGADA = {
    clave: 'pantalla-plegada', titulo: 'La pantalla del anticipo', introduccion: 'Prueba.',
    pasos: [paso('#det-motivo', 'El motivo', 'Adentro del bloque.'), paso('#det-resumen', 'Anular', 'El bloque.')],
};
const json = (datos) => JSON.stringify(datos).replace(/</g, '\\u003c');
const cabeza = `<!doctype html><html lang="es" class="dark"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="icon" href="data:,"><link rel="stylesheet" href="/css/erp-ayuda.css"><link rel="stylesheet" href="/lib/driver.js/dist/driver.css"></head>
<body style="margin:0;padding:1rem;background:#111;color:#eee;font-family:sans-serif">
<div data-ayuda-encabezado><button type="button" id="btn-ayuda" data-erp-ayuda-abrir>¿Cómo funciona?</button></div>`;
const scripts = `<script src="/lib/driver.js/dist/driver.js.iife.js"></script>
<script>/* Solo de la prueba: guarda la instancia que crea erp-recorrido.js para esperar a que termine cada transición. */
(function () { var crear = window.driver.js.driver; window.driver.js.driver = function (o) { return (window.__recorridoDriver = crear(o)); }; })();</script>
<script src="/js/seguridad-module.js"></script><script src="/js/erp-ayuda.js"></script><script src="/js/erp-recorrido.js"></script>`;

// Pantalla con la ventana «Nuevo usuario» de Seguridad: llega del servidor (con demora) y se abre con openInjectedModal.
const LISTA = `${cabeza}
<button type="button" id="btn-nuevo">Nuevo usuario</button> <a id="enlace-editar" href="/editar">Editar</a> <a id="enlace-b" href="/pestana-b">Permisos</a>
<table><tbody><tr hidden><td><button type="button" data-fila-bloquear id="fila-oculta">Bloquear</button></td></tr>
<tr><td><button type="button" data-fila-bloquear id="fila-visible">Bloquear</button></td></tr></tbody></table>
<div id="contenedor"></div>
<dialog id="ayuda-seg" class="lp-ayuda" data-erp-ayuda aria-labelledby="ayuda-seg-titulo"><div class="lp-ayuda__panel">
  <div class="lp-ayuda__cabecera"><h2 id="ayuda-seg-titulo">¿Cómo funciona Seguridad?</h2><button type="button" data-erp-ayuda-cerrar aria-label="Cerrar ayuda">x</button></div>
  <div class="lp-ayuda__cuerpo">
    <div class="ayuda-tareas" data-ayuda-lista><p class="ayuda-tareas__pregunta" id="p">¿Qué querés hacer?</p>
      <ul class="ayuda-resultados" aria-labelledby="p">${[1, 2, 3, 4, 5].map((n) => `<li><button type="button" class="ayuda-resultado" data-ayuda-abrir-guia aria-controls="g-${n}"><strong class="ayuda-resultado__titulo">Tarea ${n}</strong><span class="ayuda-resultado__resumen">Resumen ${n}</span></button></li>`).join('')}</ul></div>
    ${[1, 2, 3, 4, 5].map((n) => `<section id="g-${n}" class="ayuda-tarea" aria-labelledby="g-${n}-t" hidden><button type="button" class="btn-erp-ghost ayuda-tarea__volver" data-ayuda-volver>Todas las tareas</button><h3 id="g-${n}-t" class="ayuda-tarea__titulo" tabindex="-1">Tarea ${n}</h3>${n === 1 ? '<p class="lp-mostrame"><button type="button" data-erp-recorrido-iniciar="crear">Mostrame cómo hacerlo</button></p>' : ''}<ol class="lp-pasos"><li>Paso de la tarea ${n}.</li></ol></section>`).join('')}
  </div></div></dialog>
<script type="application/json" id="erp-recorridos">${json([CREAR, FALTA, CON_REQUISITO, editar(1), PESTANAS, FILAS])}</script>
${scripts}
<script>
var seg = window.TheBury.SeguridadModule, estado = seg.createState();
seg.bindEscapeToState(estado);
document.getElementById('btn-nuevo').addEventListener('click', function () {
  seg.openInjectedModal(estado, { url: '/modal', container: document.getElementById('contenedor'), backdropId: 'm-fondo', cardId: 'm-tarjeta', closeButtonId: 'm-cerrar' });
});
</script></body></html>`;

const MODAL = `<div id="m-fondo" class="opacity-0" style="position:fixed;inset:0;background:#0008"></div>
<div id="m-tarjeta" class="scale-95 opacity-0" data-modal-foco style="position:fixed;top:4rem;left:1rem;right:1rem;padding:1rem;background:#222">
  <form id="form-usuario" method="post" action="/guardar">
    <label>Usuario <input id="campo-usuario" name="u"></label>
    <button type="button" id="m-cerrar">Cancelar</button> <button type="submit" id="m-guardar">Guardar Usuario</button>
  </form></div>`;

const PESTANA_B = `${cabeza}<label>Permisos <input id="campo-b"></label>
<script type="application/json" id="erp-recorridos">${json([PESTANAS])}</script>${scripts}</body></html>`;

// Como «Todos» en una lista con pestañas: el campo de la pestaña B también se ve acá, junto al enlace que lleva a ella. Con «marcada», el
// enlace es la página actual (aria-current="page"), como la pestaña en la que ya está el usuario.
const conEnlace = (marcada) => `${cabeza}<a id="enlace-b" href="/pestana-b"${marcada ? ' aria-current="page"' : ''}>Permisos</a> <label>Permisos <input id="campo-b"></label>
<script type="application/json" id="erp-recorridos">${json([PESTANAS])}</script>${scripts}</body></html>`;

// Otra pantalla, con solo su recorrido de pantalla: un paso guardado de una tarea ajena no tiene que abrir nada.
const OTRA = `${cabeza}<p id="otra-parte">Otra pantalla</p>
<script type="application/json" id="erp-recorridos">${json([{ clave: 'otra', titulo: 'Recorrido de otra pantalla', introduccion: 'Prueba.', pasos: [paso('#otra-parte', 'Una parte', 'Texto.')] }])}</script>${scripts}</body></html>`;

// La pantalla que pedía el recorrido mandó al usuario a otra (Nueva venta sin caja abierta vuelve al listado): sin recorridos propios, solo el
// pedido, que _AyudaGeneral serializa aparte.
const LLEGADA = `${cabeza}<p>Para vender hace falta una caja abierta.</p>
<script type="application/json" id="erp-recorrido-pedido">${json({ clave: 'vender', titulo: 'Hacer una venta', guia: '/Ayuda/Guia/vender', requisito: { que: 'una caja abierta', recorrido: { titulo: 'Abrir la caja', url: '/Caja?recorrido=caja-abrir' } } })}</script>${scripts}</body></html>`;

const ELEGIR = `${cabeza}<table><tbody id="filas">
<tr hidden><td>Venta 0</td><td><a data-fila-ver href="/detalle?id=0">Ver</a></td></tr>
${[1, 2, 3].map((n) => `<tr><td>Venta ${n}</td><td><a data-fila-ver id="ver-${n}" href="/detalle?id=${n}">Ver</a> <button type="button" class="eliminar" id="eliminar-${n}">Eliminar</button></td></tr>`).join('')}
</tbody></table>
<details><summary id="det-resumen">Anular anticipo</summary><label>Motivo <textarea id="det-motivo"></textarea></label></details>
<div id="docs">${[1, 2].map((n) => `<div class="doc-item"><span>Documento ${n}</span><details><summary data-doc-mas id="mas-${n}">Más acciones</summary><button type="button" data-doc-regenerar id="regenerar-${n}">Regenerar</button></details></div>`).join('')}</div>
<section><div class="barra"><button type="button" data-copia id="copia-1">Nuevo</button></div><p>Formulario</p><div class="pie"><button type="button" data-copia id="copia-2">Nuevo</button></div></section>
<nav><div class="tabs"><a class="tab util" data-pestana id="pestana-1" href="/elegir#1">Conexión</a><a class="tab util" data-pestana id="pestana-2" href="/elegir#2">Configuración</a></div></nav>
<script type="application/json" id="erp-recorridos">${json([elegir(1), PLEGADO, PANTALLA_PLEGADA, TARJETAS, COPIAS, PESTANAS_BARRA])}</script>${scripts}
<script>document.querySelectorAll('.eliminar').forEach(function (b) { b.addEventListener('click', function () { window.__eliminado = b.id; }); });</script></body></html>`;
const detalleVenta = (conAnular) => `${cabeza}<p>Detalle de la venta</p>${conAnular ? '<button type="button" id="detalle-anular">Anular</button>' : ''}
<script type="application/json" id="erp-recorridos">${json([elegir(2)])}</script>${scripts}</body></html>`;

const EDICION = `${cabeza}<label>Nombre <input id="campo-editar"></label>
<script type="application/json" id="erp-recorridos">${json([editar(2)])}</script>${scripts}</body></html>`;

async function preparar(page) {
    const pedidos = { envios: 0 };
    await page.route(`${ORIGIN}/**`, async (route) => {
        const url = new URL(route.request().url());
        if (url.pathname === '/') return route.fulfill({ contentType: 'text/html', body: LISTA });
        if (url.pathname === '/editar') return route.fulfill({ contentType: 'text/html', body: EDICION });
        if (url.pathname === '/pestana-b') return route.fulfill({ contentType: 'text/html', body: PESTANA_B });
        if (url.pathname === '/otra') return route.fulfill({ contentType: 'text/html', body: OTRA });
        if (url.pathname === '/llegada') return route.fulfill({ contentType: 'text/html', body: LLEGADA });
        if (url.pathname === '/todos') return route.fulfill({ contentType: 'text/html', body: conEnlace(false) });
        if (url.pathname === '/marcada') return route.fulfill({ contentType: 'text/html', body: conEnlace(true) });
        if (url.pathname === '/elegir') return route.fulfill({ contentType: 'text/html', body: ELEGIR });
        if (url.pathname === '/detalle') return route.fulfill({ contentType: 'text/html', body: detalleVenta(url.searchParams.get('id') === '2') });
        if (url.pathname === '/modal') {
            await new Promise((r) => setTimeout(r, 400));
            return route.fulfill({ contentType: 'text/html', body: MODAL });
        }
        if (url.pathname === '/guardar') { pedidos.envios++; return route.fulfill({ contentType: 'text/html', body: 'enviado' }); }
        return route.fulfill({ path: archivo('wwwroot' + url.pathname) });
    });
    return pedidos;
}

const quieto = (page) => page.waitForFunction(() => {
    const d = /** @type {any} */ (window).__recorridoDriver;
    return d && d.isActive() && !d.getState('__transitionCallback');
});
const iniciar = (page, clave) => page.evaluate((c) => document.dispatchEvent(new CustomEvent('erp-recorrido:iniciar', { detail: { clave: c } })), clave);
const globo = (page) => page.locator('.driver-popover');

test.use({ contextOptions: { reducedMotion: 'reduce' } });

test('las vistas cumplen el contrato que usan erp-recorrido.js y erp-ayuda.js', () => {
    const general = fs.readFileSync(archivo('Views/Shared/_AyudaGeneral.cshtml'), 'utf8');
    for (const contrato of ['tarea = r.DeTarea', 'guia = ', 'accion = p.Accion', 'opcional = p.Opcional', 'navega = p.Navega', 'aqui = CatalogoAyuda.Es(r.PantallaDe(p)']) {
        expect(general, contrato).toContain(contrato);
    }
    const dialogo = fs.readFileSync(archivo('Views/Ayuda/_DialogoGuias.cshtml'), 'utf8');
    for (const contrato of ['data-ayuda-lista', 'data-ayuda-abrir-guia', 'aria-controls="@(Model.Id)-guia-@guia.Clave"', 'data-ayuda-volver',
        'class="ayuda-tarea"', 'ayuda-tarea__titulo', 'tabindex="-1"', 'data-erp-recorrido-iniciar="@recorridos[0]"', 'Mostrame cómo hacerlo',
        // Una guía con varios recorridos: un botón por recorrido, con su título.
        'data-erp-recorrido-iniciar="@clave"', 'lp-mostrame__lista']) {
        expect(dialogo, contrato).toContain(contrato);
    }
    const seguridad = fs.readFileSync(archivo('wwwroot/js/seguridad-module.js'), 'utf8');
    expect(seguridad).toContain("hasAttribute('data-erp-recorrido')");
});

test('lista «¿Qué querés hacer?»: abre la tarea en la misma ventana y vuelve con el foco donde estaba', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await page.click('#btn-ayuda');
    const ventana = page.locator('#ayuda-seg');
    await expect(ventana).toBeVisible();
    await expect(ventana.getByRole('button', { name: /Tarea 1/ })).toBeFocused();

    await ventana.getByRole('button', { name: /Tarea 3/ }).click();
    await expect(ventana.locator('[data-ayuda-lista]')).toBeHidden();
    await expect(ventana.getByRole('heading', { name: 'Tarea 3' })).toBeFocused();
    await expect(ventana.getByText('Paso de la tarea 3.')).toBeVisible();
    await expect(ventana.getByText('Paso de la tarea 1.')).toBeHidden();

    await ventana.getByRole('button', { name: 'Todas las tareas' }).filter({ visible: true }).click();
    await expect(ventana.locator('[data-ayuda-lista]')).toBeVisible();
    await expect(ventana.getByRole('button', { name: /Tarea 3/ })).toBeFocused();

    // Al cerrar y volver a abrir, empieza otra vez por la lista.
    await ventana.getByRole('button', { name: /Tarea 2/ }).click();
    await page.keyboard.press('Escape');
    await expect(ventana).toBeHidden();
    await page.click('#btn-ayuda');
    await expect(ventana.locator('[data-ayuda-lista]')).toBeVisible();
    await expect(ventana.getByText('Paso de la tarea 2.')).toBeHidden();
});

for (const [ancho, alto] of [[390, 844], [1366, 768]]) {
    test(`a ${ancho} px: acompaña la tarea, espera la ventana, deja escribir, no envía y Esc no cierra la ventana`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: alto });
        const pedidos = await preparar(page);
        await page.goto(`${ORIGIN}/`);
        await page.click('#btn-ayuda');
        await page.getByRole('button', { name: /Tarea 1/ }).click();
        await page.getByRole('button', { name: 'Mostrame cómo hacerlo' }).click();
        await expect(page.locator('#ayuda-seg')).toBeHidden();

        await expect(page.getByRole('dialog', { name: 'Crear un usuario' })).toBeVisible();
        await quieto(page);
        await page.getByRole('button', { name: 'Empezar' }).click();

        // Paso de acción: la instrucción en su fila y sin «Siguiente»: se avanza tocando el botón real.
        await expect(globo(page).locator('.driver-popover-title')).toHaveText('Abrí el formulario');
        await expect(globo(page).locator('.driver-popover-instruction-text')).toHaveText('Tocá «Nuevo usuario».');
        // La cuenta no incluye el paso opcional («Roles»): son 3, no 4.
        await expect(globo(page).locator('.driver-popover-progress-text')).toHaveText('1 de 3');
        await expect(globo(page).locator('.driver-popover-next-btn')).toBeHidden();
        await expect(globo(page).locator('.driver-popover-prev-btn')).toBeVisible();
        await quieto(page);
        await page.locator('#btn-nuevo').click();

        // La ventana llega del servidor con demora: el recorrido la espera y señala el campo, que se puede completar.
        await expect(globo(page).locator('.driver-popover-title')).toHaveText('El usuario');
        await expect(page.locator('#campo-usuario')).toHaveClass(/driver-active-element/);
        await page.locator('#campo-usuario').fill('vendedor2');
        await expect(page.locator('#campo-usuario')).toHaveValue('vendedor2');
        await quieto(page);
        await globo(page).getByRole('button', { name: 'Siguiente' }).click();

        // «Roles» es opcional y no está: se salta sin dejar un salto en la cuenta. El último paso señala «Guardar» sin enviar nada.
        await expect(globo(page).locator('.driver-popover-title')).toHaveText('Guardar');
        await expect(globo(page).locator('.driver-popover-progress-text')).toHaveText('3 de 3');
        const caja = await globo(page).boundingBox();
        expect(caja && caja.x >= 0 && caja.y >= 0 && caja.x + caja.width <= ancho + 1 && caja.y + caja.height <= alto + 1, 'el globo entra en la pantalla').toBe(true);
        await page.locator('#m-guardar').click({ force: true });
        await page.evaluate(() => /** @type {HTMLFormElement} */ (document.getElementById('form-usuario')).requestSubmit());
        await page.waitForTimeout(300);
        expect(pedidos.envios, 'durante el recorrido no se envía el formulario').toBe(0);

        // Esc cierra el recorrido; la ventana de Seguridad sigue abierta con lo escrito.
        await quieto(page);
        await page.keyboard.press('Escape');
        await expect(globo(page)).toHaveCount(0);
        await expect(page.locator('#m-tarjeta')).toBeVisible();
        await expect(page.locator('#campo-usuario')).toHaveValue('vendedor2');
        expect(await page.evaluate(() => document.documentElement.hasAttribute('data-erp-recorrido'))).toBe(false);

        // Terminado el recorrido, Esc vuelve a cerrar la ventana como siempre y el formulario se puede enviar.
        await page.keyboard.press('Escape');
        await expect(page.locator('#m-tarjeta')).toHaveCount(0);
    });
}

// Pantalla baja (320 × 256, como un zoom de 400 %): el globo usa como máximo la mitad del alto y queda al lado del botón, que se puede tocar.
test('en una pantalla baja el globo no tapa el botón que hay que tocar', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 256 });
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'filas');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('Abrí la ventana');
    await quieto(page);
    const g = await globo(page).boundingBox();
    const b = await page.locator('#fila-visible').boundingBox();
    expect(g && b && (g.y + g.height <= b.y || b.y + b.height <= g.y || g.x + g.width <= b.x || b.x + b.width <= g.x), 'el globo no tapa el botón').toBe(true);
    await page.locator('#fila-visible').click({ timeout: 3000 });
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('Listo');
});

test('si el usuario cierra la ventana a mitad de la tarea, vuelve al paso que la abre', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'crear');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#btn-nuevo').click();
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('El usuario');
    await quieto(page);
    await page.evaluate(() => { document.getElementById('contenedor').innerHTML = ''; });
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('Abrí el formulario');
    await expect(page.locator('#btn-nuevo')).toHaveClass(/driver-active-element/);
});

test('un paso obligatorio que no aparece: avisa qué falta, ofrece la guía escrita y termina', async ({ page }) => {
    test.setTimeout(30_000);
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'falta');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#btn-nuevo').click();
    const aviso = page.getByRole('dialog', { name: 'Tarea con un paso que no está' });
    await expect(aviso).toContainText('No encuentro «Algo que falta» en esta pantalla', { timeout: 12_000 });
    await expect(aviso.getByRole('link', { name: 'Leer la guía escrita' })).toHaveAttribute('href', '/Ayuda/Guia/falta');
    await aviso.getByRole('button', { name: 'Entendido' }).click();
    await expect(globo(page)).toHaveCount(0);
    expect(await page.evaluate(() => document.documentElement.hasAttribute('data-erp-recorrido'))).toBe(false);
});

test('sin lo que el recorrido necesita: dice qué tiene que haber y ofrece, en renglones aparte, cómo crearlo y la guía', async ({ page }) => {
    test.setTimeout(30_000);
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'con-requisito');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#btn-nuevo').click();
    const aviso = page.getByRole('dialog', { name: 'Bloquear un usuario cargado' });
    await expect(aviso).toContainText('No encuentro «Algo que falta» en esta pantalla. Para esto tiene que haber al menos un usuario cargado.', { timeout: 12_000 });
    await expect(aviso.getByRole('link', { name: 'Mostrame cómo: Crear un usuario' })).toHaveAttribute('href', '/?recorrido=crear');
    await expect(aviso.getByRole('link', { name: 'Leer la guía escrita' })).toHaveAttribute('href', '/Ayuda/Guia/falta');
    expect(await aviso.locator('br').count(), 'cada enlace en su renglón').toBe(2);
});

test('pedido desde la ayuda, pero la pantalla mandó al usuario a otra: avisa que empieza allá y qué tiene que haber', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/llegada?recorrido=vender`);
    const aviso = page.getByRole('dialog', { name: 'Hacer una venta' });
    await expect(aviso).toContainText('Este recorrido empieza en otra pantalla, pero el sistema te trajo acá');
    await expect(aviso).toContainText('Para esto tiene que haber una caja abierta.');
    await expect(aviso.getByRole('link', { name: 'Mostrame cómo: Abrir la caja' })).toHaveAttribute('href', '/Caja?recorrido=caja-abrir');
    await expect(aviso.getByRole('link', { name: 'Leer la guía escrita' })).toHaveAttribute('href', '/Ayuda/Guia/vender');
    expect(new URL(page.url()).search, 'el pedido se quita de la dirección').toBe('');
});

test('un recorrido que pasa a otra página sigue allá en el paso siguiente, sin volver atrás', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'editar');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#enlace-editar').click();
    await page.waitForURL(`${ORIGIN}/editar`);

    await expect(page.getByRole('dialog', { name: 'En la edición' })).toBeVisible();
    await expect(globo(page).locator('.driver-popover-progress-text')).toHaveText('2 de 2');
    await expect(globo(page).locator('.driver-popover-prev-btn')).toBeHidden();
    await expect(page.locator('#campo-editar')).toHaveClass(/driver-active-element/);
    expect(await page.evaluate(() => sessionStorage.getItem('erp-recorrido')), 'el paso guardado se usa una sola vez').toBeNull();

    // Recargar no lo repite.
    await quieto(page);
    await page.keyboard.press('Escape');
    await page.reload();
    await page.waitForTimeout(500);
    await expect(globo(page)).toHaveCount(0);
});

test('otra pestaña de la misma pantalla: sigue allá, y si el usuario ya está en ella, empieza por su paso', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'pestanas');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#enlace-b').click();
    await page.waitForURL(`${ORIGIN}/pestana-b`);
    await expect(page.getByRole('dialog', { name: 'Los permisos' })).toBeVisible();
    await expect(globo(page).locator('.driver-popover-progress-text')).toHaveText('2 de 2');
    await quieto(page);
    await page.keyboard.press('Escape');
    await expect(globo(page)).toHaveCount(0);

    // Desde la ayuda de la pestaña B: no pide volver a la lista para tocar «Permisos».
    await iniciar(page, 'pestanas');
    await expect(page.getByRole('dialog', { name: 'Los permisos' })).toBeVisible();
    await expect(page.locator('#campo-b')).toHaveClass(/driver-active-element/);
});

test('si lo del paso siguiente también se ve en esta pestaña, empieza por el principio, salvo que el enlace sea la página actual', async ({ page }) => {
    await preparar(page);
    // Como «Todos»: el campo se ve, pero el enlace a la pestaña B también. Empieza por la presentación y después pide tocar el enlace.
    await page.goto(`${ORIGIN}/todos`);
    await iniciar(page, 'pestanas');
    await expect(page.getByRole('dialog', { name: 'Asignar permisos' })).toBeVisible();
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await expect(page.locator('#enlace-b')).toHaveClass(/driver-active-element/);
    await quieto(page);
    await page.keyboard.press('Escape');
    await expect(globo(page)).toHaveCount(0);

    // El enlace es la página actual: el usuario ya está en la pestaña B y empieza por su paso.
    await page.goto(`${ORIGIN}/marcada`);
    await iniciar(page, 'pestanas');
    await expect(page.getByRole('dialog', { name: 'Los permisos' })).toBeVisible();
    await expect(page.locator('#campo-b')).toHaveClass(/driver-active-element/);
});

test('en una lista filtrada señala la fila que se ve, no la oculta que está antes', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'filas');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await expect(page.locator('#fila-visible')).toHaveClass(/driver-active-element/);
    await quieto(page);
    await page.locator('#fila-visible').click();
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('Listo');
});

for (const ancho of [1366, 390]) {
    test(`a ${ancho} px: con varias filas que sirven resalta la lista, deja elegir la fila y no acciona lo demás de la lista`, async ({ page }) => {
        await page.setViewportSize({ width: ancho, height: 800 });
        await preparar(page);
        await page.goto(`${ORIGIN}/elegir`);
        await iniciar(page, 'elegir');
        await quieto(page);
        await page.getByRole('button', { name: 'Empezar' }).click();
        await quieto(page);
        await expect(page.locator('#filas')).toHaveClass(/driver-active-element/);
        // La fila oculta por el filtro no es una opción.
        await expect(page.locator('[data-erp-recorrido-opcion]')).toHaveCount(3);
        await expect(globo(page).locator('.erp-recorrido__eleccion')).toHaveText(/Si hay varias, elegí la que necesitás/);
        await page.locator('#eliminar-1').click();
        expect(await page.evaluate(() => /** @type {any} */ (window).__eliminado), 'otra acción de la lista no reacciona').toBeUndefined();
        await expect(globo(page).locator('.driver-popover-title')).toHaveText('Elegí la venta');
        await page.locator('#ver-2').click();
        await page.waitForURL('**/detalle?id=2');
        await expect(page.locator('#detalle-anular')).toHaveClass(/driver-active-element/);
        await expect(globo(page).locator('.driver-popover-title')).toHaveText('Anular');
        await expect(globo(page).locator('.erp-recorrido__eleccion')).toHaveCount(0);
    });
}

test('si lo elegido en la lista no tiene el paso siguiente, el aviso dice que se pruebe con otra fila', async ({ page }) => {
    test.setTimeout(30_000);
    await preparar(page);
    await page.goto(`${ORIGIN}/elegir`);
    await iniciar(page, 'elegir');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#ver-1').click();
    await page.waitForURL('**/detalle?id=1');
    const aviso = globo(page).locator('.driver-popover-description');
    await expect(aviso).toContainText('Para esto tiene que haber una venta confirmada.', { timeout: 12_000 });
    await expect(aviso).toContainText('lo que elegiste en la lista no esté en ese estado: volvé atrás y probá con otro de la lista');
    await expect(aviso.getByRole('link', { name: 'Leer la guía escrita' })).toBeVisible();
    await expect(page.locator('[data-erp-recorrido-opcion]')).toHaveCount(0);
});

test('lo que está dentro de un bloque plegado no se señala hasta que el usuario lo abre', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/elegir`);
    // De pantalla: el campo plegado se salta; el título del bloque, no.
    await iniciar(page, 'pantalla-plegada');
    await quieto(page);
    await expect(globo(page).locator('.driver-popover-progress-text')).toHaveText('1 de 2');
    await page.getByRole('button', { name: 'Siguiente' }).click();
    await expect(page.locator('#det-resumen')).toHaveClass(/driver-active-element/);
    await page.getByRole('button', { name: 'Cerrar el recorrido' }).click();
    await expect(globo(page)).toHaveCount(0);
    // De tarea: al abrir el bloque, el paso siguiente señala el campo.
    await iniciar(page, 'plegado');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#det-resumen').click();
    await expect(page.locator('#det-motivo')).toHaveClass(/driver-active-element/);
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('El motivo');
});

test('en una lista de tarjetas también deja elegir, y lo plegado de las otras tarjetas no se señala', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/elegir`);
    await iniciar(page, 'tarjetas');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await expect(page.locator('#docs')).toHaveClass(/driver-active-element/);
    await expect(page.locator('#docs [data-erp-recorrido-opcion]')).toHaveCount(2);
    // Mientras se elige, la página suma lugar al final para que la última fila suba por encima del globo; después, vuelve como estaba.
    const espacio = () => page.evaluate(() => document.scrollingElement.style.scrollPaddingBottom);
    expect(await espacio()).toBe('18rem');
    await page.locator('#mas-2').click();
    await expect(page.locator('#regenerar-2')).toHaveClass(/driver-active-element/);
    expect(await espacio()).toBe('');
});

test('una barra de pestañas no es una lista: señala la primera pestaña, sin elegir', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/elegir`);
    await iniciar(page, 'pestanas-barra');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await expect(page.locator('#pestana-1')).toHaveClass(/driver-active-element/);
    await expect(page.locator('[data-erp-recorrido-opcion]')).toHaveCount(0);
});

test('el mismo botón arriba y abajo no es una lista: señala el primero, sin elegir', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/elegir`);
    await iniciar(page, 'copias');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await expect(page.locator('#copia-1')).toHaveClass(/driver-active-element/);
    await expect(page.locator('[data-erp-recorrido-opcion]')).toHaveCount(0);
    await expect(globo(page).locator('.erp-recorrido__eleccion')).toHaveCount(0);
});

test('Esc con el cursor en un campo de la ventana cierra el recorrido y deja la ventana con lo escrito', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await iniciar(page, 'crear');
    await quieto(page);
    await page.getByRole('button', { name: 'Empezar' }).click();
    await quieto(page);
    await page.locator('#btn-nuevo').click();
    await expect(globo(page).locator('.driver-popover-title')).toHaveText('El usuario');
    await quieto(page);
    await page.locator('#campo-usuario').fill('vendedor2');
    await expect(page.locator('#campo-usuario')).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(globo(page)).toHaveCount(0);
    await expect(page.locator('#m-tarjeta')).toBeVisible();
    await expect(page.locator('#campo-usuario')).toHaveValue('vendedor2');
});

test('un paso guardado que llega a una pantalla sin ese recorrido no abre ningún otro', async ({ page }) => {
    await preparar(page);
    await page.goto(`${ORIGIN}/`);
    await page.evaluate(() => sessionStorage.setItem('erp-recorrido', JSON.stringify({ clave: 'editar', paso: 1, cuando: Date.now() })));
    await page.goto(`${ORIGIN}/otra`);
    await page.waitForTimeout(600);
    await expect(globo(page)).toHaveCount(0);
    expect(await page.evaluate(() => sessionStorage.getItem('erp-recorrido')), 'el paso guardado se descarta').toBeNull();
});
