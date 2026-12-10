// Gate del harness e2e-js: cada spec debe aprobar al menos las pruebas declaradas en e2e-js/expected-tests.json,
// sin specs sin registrar, y sin omitidas, falladas ni flaky. Evita que una corrida vacía o un spec perdido pase en verde.
// Uso: node scripts/qa/verificar-harness.js <reporte-json-de-playwright>
'use strict';
const fs = require('fs');
const path = require('path');

const reporte = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const minimos = JSON.parse(fs.readFileSync(path.join(__dirname, '..', '..', 'e2e-js', 'expected-tests.json'), 'utf8'));

const aprobadas = {};
(function recorrer(suite, archivo) {
    const f = path.basename(suite.file || archivo || '');
    for (const spec of suite.specs || []) {
        for (const t of spec.tests) if (t.status === 'expected') aprobadas[f] = (aprobadas[f] || 0) + 1;
    }
    for (const hija of suite.suites || []) recorrer(hija, f);
})({ suites: reporte.suites });

const errores = [];
for (const [archivo, minimo] of Object.entries(minimos)) {
    const n = aprobadas[archivo] || 0;
    if (!(minimo > 0)) errores.push(`${archivo}: el mínimo declarado debe ser mayor que cero`);
    else if (n < minimo) errores.push(`${archivo}: ${n} aprobadas, se esperaban al menos ${minimo}`);
}
for (const archivo of Object.keys(aprobadas)) {
    if (!(archivo in minimos)) errores.push(`${archivo}: spec sin registrar en e2e-js/expected-tests.json`);
}
const s = reporte.stats;
if (!Object.keys(minimos).length) errores.push('e2e-js/expected-tests.json está vacío');
if (s.skipped || s.unexpected || s.flaky) errores.push(`omitidas=${s.skipped} falladas=${s.unexpected} flaky=${s.flaky}`);

console.log(JSON.stringify(s), JSON.stringify(aprobadas));
if (errores.length) {
    errores.forEach((e) => console.error(`::error::Harness e2e-js: ${e}`));
    process.exit(1);
}
