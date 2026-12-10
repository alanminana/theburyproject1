// @ts-check
/**
 * Teclado de pestañas (GLOB-04A): [role="tablist"][data-tabs-teclado] en shared-ui.js.
 *
 * Sin app ni base: carga el markup real de cada tablist (extraído de su vista) y shared-ui.js real. La activación de
 * cada pantalla se reemplaza por un listener de click mínimo: lo que se prueba es que el teclado la dispara.
 * Contra el JS anterior (para ver el defecto):  JS_DIR=<carpeta con el shared-ui.js viejo>
 */
const fs = require('fs');
const path = require('path');
const { test, expect } = require('playwright/test');

const raiz = path.join(__dirname, '..');
const JS_DIR = process.env.JS_DIR || path.join(raiz, 'wwwroot/js');

const VISTAS = [
    'Views/Credito/Index_tw.cshtml',
    'Views/Caja/_ConciliacionTabs.cshtml',
    'Views/PlantillaContratoCredito/CreateEdit.cshtml',
];

/** Markup real del tablist, sin las expresiones Razor de los contadores. */
function tablist(vista) {
    const fuente = fs.readFileSync(path.join(raiz, vista), 'utf8');
    const apertura = fuente.indexOf('role="tablist"');
    const inicio = fuente.lastIndexOf('<div', apertura);
    const fin = fuente.indexOf('</div>', apertura) + '</div>'.length;
    return fuente.slice(inicio, fin).replace(/@[A-Za-z][\w.]*(\([^<]*\))?/g, '0');
}

async function montar(page, vista) {
    await page.setContent(`<!doctype html><html><body><button id="antes">antes</button>${tablist(vista)}<button id="despues">después</button></body></html>`);
    await page.evaluate(() => {
        const tabs = Array.from(document.querySelectorAll('[role="tab"]'));
        tabs.forEach((tab) => tab.addEventListener('click', () => {
            tabs.forEach((otra) => otra.setAttribute('aria-selected', String(otra === tab)));
        }));
    });
    await page.addScriptTag({ path: path.join(JS_DIR, 'shared-ui.js') });
    return page.getByRole('tab');
}

for (const vista of VISTAS) {
    test.describe(vista, () => {
        test('flechas, Inicio y Fin mueven foco y selección, con vuelta en los extremos', async ({ page }) => {
            const tabs = await montar(page, vista);
            const ultima = (await tabs.count()) - 1;
            const activa = async (i) => {
                await expect(tabs.nth(i)).toBeFocused();
                await expect(tabs.nth(i)).toHaveAttribute('aria-selected', 'true');
            };
            await tabs.first().focus();
            await page.keyboard.press('ArrowRight');
            await activa(1);
            await page.keyboard.press('End');
            await activa(ultima);
            await page.keyboard.press('ArrowRight');
            await activa(0);
            await page.keyboard.press('ArrowLeft');
            await activa(ultima);
            await page.keyboard.press('Home');
            await activa(0);
        });

        test('Tab entra y sale por la pestaña seleccionada, también si cambió por código', async ({ page }) => {
            const tabs = await montar(page, vista);
            await expect(tabs.first()).toHaveAttribute('tabindex', '0');
            await tabs.nth(1).evaluate((t) => /** @type {HTMLElement} */ (t).click());
            await expect(tabs.nth(1)).toHaveAttribute('tabindex', '0');
            await expect(tabs.first()).toHaveAttribute('tabindex', '-1');

            await page.locator('#antes').focus();
            await page.keyboard.press('Tab');
            await expect(tabs.nth(1)).toBeFocused();
            await page.keyboard.press('Tab');
            await expect(page.locator('#despues')).toBeFocused();
        });
    });
}
