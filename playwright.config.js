// @ts-check
/**
 * Playwright E2E — Fase 16.7
 * Ejecutar: npx playwright test
 *
 * Prerequisitos:
 *   1. App corriendo: dotnet run --project TheBuryProject.csproj
 *   2. Variables de entorno:
 *      $env:E2E_USER = "nombreusuario"
 *      $env:E2E_PASS = "contraseña"
 *   3. Browsers instalados: npx playwright install chromium
 */
const { defineConfig, devices } = require('playwright/test');
const sinInternet = require('./playwright.sin-internet.js');

const BASE_URL = process.env.E2E_BASE_URL || 'http://localhost:5187';
const AUTH_FILE = 'e2e/.auth/user.json';

module.exports = defineConfig({
    testDir: './e2e',
    fullyParallel: false,
    forbidOnly: !!process.env.CI,
    // UI-5F: retries:1 documentado — fallos confirmados flaky por timing de red/fonts en CI local.
    // Con el bloqueo de Google Fonts en beforeEach, el retry es solo safety-net para condiciones de carga.
    retries: 1,
    workers: 1,
    reporter: [
        ['list'],
        ['html', { outputFolder: 'qa-evidence/e2e/playwright-report', open: 'never' }],
        // C-03: con PLAYWRIGHT_JSON_OUTPUT_NAME (CI) se emite el JSON que consume scripts/qa/control-omitidos.js.
        ...(process.env.PLAYWRIGHT_JSON_OUTPUT_NAME ? [['json']] : []),
    ],
    outputDir: 'qa-evidence/e2e/test-results',

    use: {
        ...sinInternet,
        baseURL: BASE_URL,
        screenshot: 'only-on-failure',
        trace: 'retain-on-failure',
        video: 'off',
        locale: 'es-AR',
        actionTimeout: 10_000,
        navigationTimeout: 20_000,
    },

    projects: [
        // ── Proyecto de setup (login único) ─────────────────────────────
        {
            name: 'setup',
            testMatch: /global-setup\.js/,
            use: { baseURL: BASE_URL },
        },

        // ── Viewports requeridos en Fase 16.7 ───────────────────────────
        {
            name: '1366x768',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 1366, height: 768 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
        {
            name: '1280x720',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 1280, height: 720 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
        {
            name: '768x1024',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 768, height: 1024 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
        {
            name: '390x844',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 390, height: 844 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },

        // ── Viewports adicionales UI-4E ──────────────────────────────────
        {
            name: '1440x900',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 1440, height: 900 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
        {
            name: '360x740',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 360, height: 740 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
        {
            name: '412x915',
            use: {
                ...devices['Desktop Chrome'],
                viewport: { width: 412, height: 915 },
                storageState: AUTH_FILE,
            },
            dependencies: ['setup'],
        },
    ],
});
