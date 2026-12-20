// Aviso informativo (no bloquea): lista las capturas del centro de ayuda cuyas vistas de origen cambiaron después de generarlas.
// Compara el hash guardado en wwwroot/ayuda/capturas/manifest.json con el archivo actual. Regenerarlas: npm run ayuda:capturas.
import { createHash } from 'node:crypto';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const raiz = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const manifiesto = join(raiz, 'wwwroot', 'ayuda', 'capturas', 'manifest.json');
if (!existsSync(manifiesto)) {
    console.log('No hay manifest.json de capturas: generarlas con npm run ayuda:capturas.');
    process.exit(0);
}

const hash = (relativa) => createHash('sha256').update(readFileSync(join(raiz, relativa))).digest('hex').slice(0, 16);
const desactualizadas = [];
for (const captura of JSON.parse(readFileSync(manifiesto, 'utf8')).capturas) {
    const cambiadas = captura.origen.filter((o) => !existsSync(join(raiz, o.vista)) || hash(o.vista) !== o.hash).map((o) => o.vista);
    if (cambiadas.length) desactualizadas.push(`${captura.archivo}: cambió ${cambiadas.join(', ')}`);
}

if (desactualizadas.length) {
    console.log(`Capturas para revisar (${desactualizadas.length}). Si la pantalla cambió a la vista, regenerarlas con npm run ayuda:capturas:`);
    desactualizadas.forEach((d) => console.log(`  - ${d}`));
} else {
    console.log('Las capturas del centro de ayuda están al día con sus vistas.');
}
