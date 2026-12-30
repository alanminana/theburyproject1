// @ts-check
/**
 * Capturas del centro de ayuda (ERP-UI-STANDARD §15 bis, docs/ui/ayuda/como-agregar-una-guia.md).
 * Genera wwwroot/ayuda/capturas/<modulo>/<guia>/<paso>-<1366|390>.png y manifest.json desde una instancia con datos SINTÉTICOS:
 * base *_Preview o la efímera del CI, sembrada con AyudaCapturasE2ESeedRunner. Las capturas son contenido del manual y se versionan.
 *
 *   $env:E2E_BASE_URL = "http://127.0.0.1:5288"; $env:E2E_USER = "..."; $env:E2E_PASS = "..."
 *   npm run ayuda:capturas
 *
 * El login reutiliza e2e/global-setup.js. El usuario debe ver Ventas y Moneda (administrador de la base sintética).
 *
 * También recorre de punta a punta cada recorrido guiado, a 1366 y a 390 (e2e-ayuda/recorridos.spec.js):
 *   npm run ayuda:recorridos
 */
const { defineConfig, devices } = require('playwright/test');
const sinInternet = require('./playwright.sin-internet.js');

const BASE_URL = process.env.E2E_BASE_URL || 'http://127.0.0.1:5288';
// Sesión de los recorridos: la de e2e/global-setup.js, u otra guardada aparte para correr con otro usuario a la vez (con --no-deps).
const SESION = process.env.RECORRIDOS_SESION || 'e2e/.auth/user.json';

module.exports = defineConfig({
    fullyParallel: false,
    forbidOnly: !!process.env.CI,
    retries: 0,
    workers: 1,
    reporter: [['list']],
    outputDir: 'qa-evidence/ayuda/test-results',
    use: {
        ...sinInternet,
        baseURL: BASE_URL,
        locale: 'es-AR',
        timezoneId: 'America/Argentina/Buenos_Aires',
        contextOptions: { reducedMotion: 'reduce' },
        actionTimeout: 10_000,
        navigationTimeout: 20_000,
    },
    projects: [
        { name: 'setup', testDir: './e2e', testMatch: /global-setup\.js/ },
        {
            name: 'capturas',
            testDir: './e2e-ayuda',
            testMatch: /capturas\.spec\.js/,
            dependencies: ['setup'],
            use: { ...devices['Desktop Chrome'], storageState: 'e2e/.auth/user.json' },
        },
        {
            name: 'recorridos-1366',
            testDir: './e2e-ayuda',
            testMatch: /recorridos\.spec\.js/,
            dependencies: ['setup'],
            use: { ...devices['Desktop Chrome'], viewport: { width: 1366, height: 768 }, storageState: SESION },
        },
        {
            name: 'recorridos-390',
            testDir: './e2e-ayuda',
            testMatch: /recorridos\.spec\.js/,
            dependencies: ['setup'],
            use: { ...devices['Desktop Chrome'], viewport: { width: 390, height: 844 }, storageState: SESION },
        },
    ],
});
