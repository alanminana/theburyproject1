// Comprueba que wwwroot/css/tailwind.css sea exactamente el resultado de compilar tailwind-input.css.
// Ignora solo el fin de línea (CRLF en el checkout, LF al compilar). No modifica el archivo versionado.
import { execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const raiz = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const paquete = createRequire(import.meta.url).resolve('@tailwindcss/cli/package.json');
const cli = join(dirname(paquete), 'dist/index.mjs');
const temporal = mkdtempSync(join(tmpdir(), 'tailwind-'));
const salida = join(temporal, 'tailwind.css');
const leer = (ruta) => readFileSync(ruta, 'utf8').replace(/\r\n/g, '\n');

try {
    execFileSync(process.execPath, [cli, '-i', 'wwwroot/css/tailwind-input.css', '-o', salida], { cwd: raiz, stdio: 'ignore' });
    if (leer(salida) !== leer(join(raiz, 'wwwroot/css/tailwind.css'))) {
        console.error('wwwroot/css/tailwind.css no coincide con su fuente. Ejecutar: npm run css:build');
        process.exitCode = 1;
    } else {
        console.log('tailwind.css coincide con su fuente.');
    }
} finally {
    rmSync(temporal, { recursive: true, force: true });
}
