// Lista de tareas del manual de usuario, por módulo, armada desde la matriz de cobertura (fuente única).
// Cada fila de docs/ui/ayuda/manual-usuario/cobertura.md es una tarea. Se tacha cuando tiene las cuatro cosas:
//   1. guía escrita (columna «Artículo», sin «—» ni «Parcial»);
//   2. recorrido «Mostrame cómo hacerlo» (alguna clave en «Recorrido»);
//   3. probada con datos: el runner llegó al último paso a 1366 y a 390 («Verificado» empieza con «Sí»);
//   4. probada sin datos, en un ERP recién instalado: llega al final o avisa qué falta («Sin datos» empieza con «Llega» o «Avisa»).
// Lo que queda en «Pendiente» también la deja abierta, salvo las referencias a problemas de uso informados aparte (U-nn).
//
//   node scripts/ayuda/lista-de-tareas.mjs            escribe docs/ui/ayuda/manual-usuario/lista-de-tareas.md
//   node scripts/ayuda/lista-de-tareas.mjs --check    falla si el archivo no está al día con la matriz
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const raiz = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const carpeta = join(raiz, 'docs', 'ui', 'ayuda', 'manual-usuario');
const matriz = readFileSync(join(carpeta, 'cobertura.md'), 'utf8').split(/\r?\n/);
const salida = join(carpeta, 'lista-de-tareas.md');

// Claves de los recorridos del catálogo: en «Recorrido» también hay otros textos entre comillas invertidas (rutas, atributos).
const catalogo = new Set();
for (const archivo of readdirSync(join(raiz, 'Helpers', 'Ayuda'), { recursive: true })) {
    if (!String(archivo).endsWith('.cs')) continue;
    const fuente = readFileSync(join(raiz, 'Helpers', 'Ayuda', String(archivo)), 'utf8');
    for (const m of fuente.matchAll(/(?:new|Conversion)\("([a-z0-9-]+)", "[^"]+",\s*(?!Clave\b)/g)) catalogo.add(m[1]);
}
const soloUsabilidad = (p) => p === '' || p === '—' || p.startsWith('— (') || /^(U-[\w-]+[\s,;y]*)+$/.test(p);
const lineas = [];
let titulo = null;
let total = 0;
let hechas = 0;

for (const linea of matriz) {
    if (linea.startsWith('## Resumen')) break;
    if (linea.startsWith('## ') && !linea.startsWith('## Leyenda')) {
        titulo = linea.slice(3).replace(/^\d+\.\s*/, '');
        lineas.push('', `## ${titulo}`);
        continue;
    }
    if (linea.startsWith('### ')) {
        lineas.push('', linea);
        continue;
    }
    if (!titulo || !linea.startsWith('| ') || linea.startsWith('| Funcionalidad') || linea.startsWith('|---')) continue;
    const c = linea.replace(/^\|\s*|\s*\|$/g, '').split(' | ').map((x) => x.trim());
    if (c.length < 8) continue;
    const [funcion, , , articulo, recorrido, verificado, sinDatos, pendiente] = c;
    const claves = [...recorrido.matchAll(/`([a-z0-9]+(?:-[a-z0-9]+)+)`/g)].map((m) => m[1]).filter((k) => catalogo.has(k));
    const falta = [];
    if (articulo === '—' || articulo.startsWith('Parcial')) falta.push('guía escrita');
    if (claves.length === 0) falta.push(`recorrido: ${recorrido}`);
    else {
        if (!verificado.startsWith('Sí')) falta.push(`probada con datos: ${verificado}`);
        if (!/^(Llega|Avisa)/.test(sinDatos)) falta.push(`probada sin datos: ${sinDatos}`);
    }
    if (!soloUsabilidad(pendiente)) falta.push(`pendiente: ${pendiente}`);
    total++;
    if (falta.length === 0) hechas++;
    lineas.push(`- [${falta.length ? ' ' : 'x'}] ${funcion}${claves.length ? ` — \`${claves.join('`, `')}\`` : ''}`);
    for (const f of falta) lineas.push(`    - Falta ${f}`);
}

const texto = [
    '# Manual de usuario: lista de tareas por módulo',
    '',
    'Se genera con `node scripts/ayuda/lista-de-tareas.mjs` desde [`cobertura.md`](cobertura.md): no se edita a mano. Cada función del ERP es',
    'una tarea, y se tacha cuando tiene **guía escrita**, **recorrido** «Mostrame cómo hacerlo», está **probada con datos** (llega al último',
    'paso a 1366 y a 390) y **probada sin datos** (en un ERP recién instalado llega al final o avisa qué falta y ofrece cómo crearlo). Lo que',
    'quede en «Pendiente» también la deja abierta, salvo los problemas de uso informados aparte en [`usabilidad.md`](usabilidad.md).',
    '',
    `**Avance:** ${hechas} de ${total} tareas tachadas.`,
    ...lineas,
    '',
].join('\n');

if (process.argv.includes('--check')) {
    const actual = readFileSync(salida, 'utf8').replace(/\r\n/g, '\n');
    if (actual !== texto) {
        console.error('lista-de-tareas.md no está al día con cobertura.md: correr node scripts/ayuda/lista-de-tareas.mjs');
        process.exit(1);
    }
    console.log(`lista-de-tareas.md al día: ${hechas} de ${total}.`);
} else {
    writeFileSync(salida, texto);
    console.log(`lista-de-tareas.md: ${hechas} de ${total} tareas tachadas.`);
}
