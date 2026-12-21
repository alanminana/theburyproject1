// Cotizador / carrito de Venta (contenido armado por JS con innerHTML) y paginas de Cotizacion.
'use strict';

module.exports = [
  {
    nombre: 'Venta/Create (cotizador): cliente, producto, cantidad, formas de pago calculadas, elegir, desglose y quitar',
    async fn(E, page) {
      await E.ir(page, '/Venta/Create');
      const cad = async () => { const m = page.locator('#cliente-actualizar-datos-modal[open]'); if (await m.isVisible().catch(() => false)) { await m.locator('[data-cad-later]').click(); E.interacciones++; E.check('el aviso <dialog> de actualizar datos del cliente se cierra con "mas tarde"', await m.waitFor({ state: 'hidden', timeout: 3000 }).then(() => true).catch(() => false)); } };
      const elegir = async (campo, lista, que) => {
        await page.fill(campo, 'an'); E.interacciones++;
        const opcion = page.locator(`${lista} button[role="option"]`).first();
        const hay = await opcion.waitFor({ state: 'visible', timeout: 6000 }).then(() => true).catch(() => false);
        E.check(`la lista de ${que} (innerHTML) se muestra con resultados`, hay);
        if (!hay) return null;
        const nombre = ((await opcion.locator('strong').first().innerText()) || '').trim();
        await opcion.click(); E.interacciones++; await page.waitForTimeout(700); await cad();
        return nombre;
      };
      const cliente = await elegir('#cotizacion-cliente-buscar', '#cotizacion-clientes-dropdown', 'clientes');
      E.check('el cliente elegido queda a la vista', !!cliente && (await page.locator('#cotizacion-cliente-nombre').innerText()).includes(cliente), cliente);
      const producto = await elegir('#cotizacion-producto-buscar', '#cotizacion-productos-dropdown', 'productos');
      if (!producto) return;
      const linea = page.locator('#cotizacion-productos-tbody .cart-row').first();
      E.check('el producto agregado aparece en la venta (contenido generado por JS)', (await linea.innerText()).includes(producto.slice(0, 12)), producto.slice(0, 40));
      await linea.getByRole('button', { name: 'Sumar' }).click({ timeout: 3000 }).catch(() => {}); E.interacciones++;
      const formas = page.locator('#cotizacion-resultados-tbody tr[data-cotizacion-row-key]');
      const calculado = await formas.first().waitFor({ state: 'visible', timeout: 15000 }).then(() => true).catch(() => false);
      E.check('las formas de pago se calculan solas', calculado, await formas.count());
      if (calculado) {
        await page.locator('#cotizacion-resultados-tbody [data-cotizacion-elegir]').last().click(); E.interacciones++;
        E.check('la barra muestra el total de la forma elegida', /\d/.test(await page.locator('#cotizacion-seleccion-total-a-cobrar').innerText()));
        await E.click(page, '#cotizacion-desglose > summary');
        await page.keyboard.press('Escape');
      }
      await linea.locator('[data-cotizacion-eliminar-index]').click(); E.interacciones++;
      await E.click(page, '#cotizacion-quitar-confirm');
      E.check('quitar el producto deja la venta vacia', (await page.locator('#cotizacion-productos-tbody .cart-row').count()) === 0);
    },
  },
  {
    nombre: 'Cotizacion: listado, detalle, impresion y descarga PDF bajo Enforce',
    async fn(E, page) {
      await E.ir(page, '/Cotizacion/Listado');
      const det = await page.locator('a[href*="/Cotizacion/Detalles/"]').first().getAttribute('href').catch(() => null);
      E.check('hay una cotizacion sembrada con enlace de detalle', !!det);
      if (!det) return;
      const r = await E.ir(page, det);
      E.check('Detalles responde 200', r.status() === 200, r.status());
      const id = det.split('/').pop().split('?')[0];
      const pdf = await page.context().request.get(`${E.opts.base}/Cotizacion/DescargarPdf/${id}`);
      E.check('DescargarPdf responde 200 application/pdf con cabecera CSP', pdf.status() === 200 && /pdf/.test(pdf.headers()['content-type'] || '') && !!pdf.headers()['content-security-policy'], `${pdf.status()} ${pdf.headers()['content-type']}`);
      E.check('el PDF tiene firma %PDF', (await pdf.body()).slice(0, 4).toString() === '%PDF');
      const link = page.locator('a[href*="DescargarPdf"]').first();
      if (await link.count()) {
        const [dl] = await Promise.all([page.waitForEvent('download', { timeout: 15000 }).catch(() => null), link.click()]);
        E.interacciones++;
        E.check('el boton PDF dispara una descarga', !!dl && /\.pdf$/i.test(dl.suggestedFilename()), dl && dl.suggestedFilename());
      }
      const impHref = await page.locator('a[href*="/Cotizacion/Imprimir/"]').first().getAttribute('href').catch(() => null);
      E.check('el detalle ofrece el enlace de impresion', !!impHref);
      if (impHref) {
        await page.addInitScript(() => { window.__printCalls = 0; window.print = () => { window.__printCalls++; }; });
        const ri = await E.ir(page, impHref);
        E.check('Imprimir responde 200 HTML', ri.status() === 200 && /html/.test(ri.headers()['content-type'] || ''), ri.status());
        await page.evaluate(() => { window.__printCalls = 0; window.print = () => { window.__printCalls++; }; });
        await E.click(page, '[data-action="print"]');
        E.check('el boton Imprimir (data-action) invoca window.print() bajo Enforce', (await page.evaluate(() => window.__printCalls)) === 1);
      }
    },
  },
];
