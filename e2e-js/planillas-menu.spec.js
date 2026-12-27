// @ts-check
/**
 * «Importar / Exportar» de los listados (ViewComponent PlanillasMenu, 2026-12-27): planillas-menu.js pone al día los enlaces
 * que bajan una planilla cuando el listado filtra sin recargar (Catálogo › Productos avisa inventario:resultados; Proveedores,
 * listado:resultados). Todos los enlaces con data-planillas-filtro toman el filtro de la dirección, conservan lo propio
 * (entidad, formato) y no se llevan parámetros que la planilla no entiende. Con data-planillas-filtro vacío (categorías y
 * marcas, que no filtran) no se tocan.
 *
 * Sin app ni base: markup mínimo con los atributos del componente y el JS real.
 *
 * Ejecutar:  npx.cmd playwright test -c playwright.js-harness.config.js planillas-menu
 */
const { test, expect } = require('playwright/test');
const fs = require('fs');
const path = require('path');

const ORIGIN = 'http://harness.test';
const RAIZ = path.join(__dirname, '..');
const FILTRO = 'SearchTerm OrderBy OrderDirection Estado CategoriaId MarcaId StockBajo ListaPrecioId';

const CUERPO = `
<a id="excel" href="/Planillas/Descargar?entidad=Producto&amp;formato=Excel&amp;SearchTerm=viejo" data-planillas-filtro="${FILTRO}">Excel</a>
<a id="csv" href="/Planillas/Descargar?entidad=Producto&amp;formato=Csv&amp;SearchTerm=viejo" data-planillas-filtro="${FILTRO}">CSV</a>
<a id="precios" href="/Planillas/DescargarPrecios?formato=Excel" data-planillas-filtro="${FILTRO}">Precios</a>
<a id="categorias" href="/Planillas/Descargar?entidad=Categoria&amp;formato=Excel" data-planillas-filtro="">Categorías</a>`;

async function montar(page, direccion) {
    const errores = [];
    page.on('pageerror', (e) => errores.push(e.message));
    await page.route(`${ORIGIN}/**`, (route) => {
        const ruta = new URL(route.request().url()).pathname;
        if (ruta === '/Catalogo') {
            return route.fulfill({
                contentType: 'text/html; charset=utf-8',
                body: `<!doctype html><html lang="es"><head><meta charset="utf-8"><link rel="icon" href="data:,"></head><body>${CUERPO}<script src="/js/planillas-menu.js"></script></body></html>`,
                headers: { 'content-security-policy': "default-src 'self'; script-src 'self'; script-src-attr 'none'; img-src data:" },
            });
        }
        return route.fulfill({ contentType: 'text/javascript; charset=utf-8', body: fs.readFileSync(path.join(RAIZ, `wwwroot${ruta}`), 'utf8') });
    });
    await page.goto(`${ORIGIN}${direccion}`);
    return errores;
}

/** Filtra «sin recargar»: cambia la dirección y avisa como lo hace el listado. */
async function filtrar(page, consulta, evento) {
    await page.evaluate(({ consulta, evento }) => {
        history.replaceState(null, '', '/Catalogo' + consulta);
        document.dispatchEvent(new CustomEvent(evento));
    }, { consulta, evento });
}

const consultaDe = async (page, id) =>
    Object.fromEntries(new URL(await page.locator(`#${id}`).getAttribute('href') ?? '', ORIGIN).searchParams);

for (const evento of ['inventario:resultados', 'listado:resultados']) {
    test(`${evento}: todos los enlaces toman el filtro nuevo y conservan entidad y formato`, async ({ page }) => {
        const errores = await montar(page, '/Catalogo');
        await filtrar(page, '?searchTerm=+heladera+&stockBajo=true&page=3&vista=tarjetas', evento);

        // La dirección puede traer otra capitalización; lo que no entiende la planilla (página, vista) no se lleva.
        expect(await consultaDe(page, 'excel')).toEqual({ entidad: 'Producto', formato: 'Excel', searchTerm: 'heladera', stockBajo: 'true' });
        expect(await consultaDe(page, 'csv')).toEqual({ entidad: 'Producto', formato: 'Csv', searchTerm: 'heladera', stockBajo: 'true' });
        expect(await consultaDe(page, 'precios')).toEqual({ formato: 'Excel', searchTerm: 'heladera', stockBajo: 'true' });
        expect(new URL(await page.locator('#excel').getAttribute('href') ?? '', ORIGIN).pathname).toBe('/Planillas/Descargar');
        expect(errores).toEqual([]);
    });
}

test('un filtro que se borra deja de bajarse, y los enlaces sin filtro no se tocan', async ({ page }) => {
    const errores = await montar(page, '/Catalogo?SearchTerm=viejo');
    const categorias = await page.locator('#categorias').getAttribute('href');

    await filtrar(page, '?Estado=todos&SearchTerm=', 'inventario:resultados');

    expect(await consultaDe(page, 'excel')).toEqual({ entidad: 'Producto', formato: 'Excel', Estado: 'todos' });
    expect(await page.locator('#categorias').getAttribute('href')).toBe(categorias);
    expect(errores).toEqual([]);
});
