// Exporta la lista nominal de Razor, CSS y JavaScript versionados a docs/ui/ui-frontend-inventory.csv.
// Uso: node scripts/frontend/inventario-frontend.mjs   (los archivos nuevos deben estar en el índice de git)
import { execFileSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const raiz = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const archivos = execFileSync('git', ['-c', 'core.quotepath=false', 'ls-files', '--', '*.cshtml', '*.razor', 'wwwroot/*.css', 'wwwroot/*.js'], { cwd: raiz, encoding: 'utf8' })
    .split('\n').filter(Boolean).sort();

const tipo = (a) => (/\.(cshtml|razor)$/.test(a) ? 'razor' : a.endsWith('.css') ? 'css' : 'js');
const origen = (a) => (a.startsWith('wwwroot/lib/') ? 'terceros' : a === 'wwwroot/css/tailwind.css' ? 'generado' : 'propio');
const area = (a) => a.split('/').slice(0, -1).join('/');
const lineas = (a) => readFileSync(resolve(raiz, a), 'utf8').split('\n').length - 1;
const celda = (v) => (/[",]/.test(v) ? `"${v.replaceAll('"', '""')}"` : v);

const filas = archivos.map((a) => [tipo(a), origen(a), area(a), a, lineas(a)].map((v) => celda(String(v))).join(','));
writeFileSync(resolve(raiz, 'docs/ui/ui-frontend-inventory.csv'), `tipo,origen,carpeta,ruta,lineas\r\n${filas.join('\r\n')}\r\n`);

const total = {};
for (const a of archivos) total[`${tipo(a)} ${origen(a)}`] = (total[`${tipo(a)} ${origen(a)}`] ?? 0) + 1;
console.log(archivos.length, total, 'Areas/Identity:', archivos.filter((a) => a.startsWith('Areas/Identity/')).length);
