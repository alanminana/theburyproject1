// Genera la configuración de Codex desde la de Claude, que es la fuente única:
//   - .claude/agents/<n>.md  -> .codex/agents/<n>.toml (rol de Codex con el mismo cuerpo como developer_instructions);
//   - .claude/skills/<n>     -> .agents/skills/<n>/SKILL.md (registro: mismo name y description, remite a la fuente sin copiarla).
// Todos los roles corren en solo lectura (AGENTS.md: solo Claude escribe); a los agentes que en Claude escriben (tools con
// Write o Edit) se les antepone ADAPTACION, que convierte la escritura en una propuesta para Claude.
// Las skills manuales en Claude (skillOverrides user-invocable-only o disable-model-invocation) quedan manuales en Codex
// (agents/openai.yaml con allow_implicit_invocation: false).
// Uso: node scripts/agentes/sincronizar-codex.mjs          (escribe)
//      node scripts/agentes/sincronizar-codex.mjs --check  (solo compara; sale con 1 si algo difiere)
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

// Skills del proyecto que Codex registra. Quedan fuera las que mantiene un instalador externo (skills-lock.json,
// impeccable, ui-ux-pro-max con su propia variante en .codex/skills) y las exclusivas del rol de Claude como coordinador
// y único escritor (codex-review-protocolo, integracion-por-tandas, ui-module; ver AGENTS.md → Roles).
const SKILLS_CODEX = [
    'clasificacion-warnings', 'codebase-memory-protocolo', 'context7-protocolo', 'csharp-testing', 'dotnet-patterns',
    'manual-usuario', 'modulo-ui-refactor', 'normalize-razor-structure', 'playwright-protocolo', 'purga-segura', 'refactor-modulo',
    'tailwind-protocolo', 'timeouts-y-procesos', 'ui-responsive-protocolo',
];
const MARCA = 'Generado por scripts/agentes/sincronizar-codex.mjs';
const ESFUERZOS = { low: 'low', medium: 'medium', high: 'high', xhigh: 'xhigh', max: 'xhigh' };
const ADAPTACION = [
    '## Adaptación para Codex', '',
    'En este repositorio solo Claude escribe archivos (`AGENTS.md` → "Autonomía y autorizaciones" y "Revisión independiente"), y este',
    'rol corre con `sandbox_mode = "read-only"`. Donde las instrucciones siguientes pidan crear o editar archivos, no lo hagas: devolvé',
    'una propuesta concreta (archivo, cambio exacto y cómo verificarlo) para que Claude la aplique. Con Codex como interlocutor,',
    'delegala según "Coordinación Codex → Claude Code". El resto de las instrucciones rige igual.', '', '---', '', '',
].join('\n');

const raiz = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const leer = (ruta) => readFileSync(join(raiz, ruta), 'utf8').replace(/\r\n/g, '\n');
const check = process.argv.includes('--check');

function frontmatter(ruta) {
    const texto = leer(ruta);
    const m = /^---\n([\s\S]*?)\n---\n/.exec(texto);
    if (!m) throw new Error(`${ruta}: sin frontmatter`);
    const lineas = Object.fromEntries(m[1].split('\n').map((l) => /^([A-Za-z-]+):(.*)$/.exec(l)).filter(Boolean).map((x) => [x[1], x[0]]));
    const valor = (clave) => {
        const v = (lineas[clave] ?? '').slice(clave.length + 1).trim();
        if (v.startsWith('"') && v.endsWith('"')) return JSON.parse(v);
        if (v.startsWith("'") && v.endsWith("'")) return v.slice(1, -1).replace(/''/g, "'");
        return v;
    };
    return { lineas, valor, cuerpo: texto.slice(m[0].length).replace(/^\n+/, '').replace(/\s+$/, '') + '\n' };
}

const esperados = new Map(); // ruta relativa -> contenido (LF)

for (const archivo of readdirSync(join(raiz, '.claude/agents')).filter((f) => f.endsWith('.md')).sort()) {
    const ruta = `.claude/agents/${archivo}`;
    const fm = frontmatter(ruta);
    const nombre = fm.valor('name');
    if (`${nombre}.md` !== archivo) throw new Error(`${ruta}: name "${nombre}" no coincide con el archivo`);
    if (fm.cuerpo.includes("'''")) throw new Error(`${ruta}: el cuerpo contiene ''' y no cabe en un literal TOML`);
    const esfuerzo = ESFUERZOS[fm.valor('effort')];
    const escribe = fm.valor('tools').split(',').some((h) => ['Write', 'Edit', 'NotebookEdit'].includes(h.trim()));
    esperados.set(`.codex/agents/${nombre}.toml`, [
        `# ${MARCA} desde ${ruta}: no editar a mano.`,
        `name = ${JSON.stringify(nombre)}`,
        `description = ${JSON.stringify(fm.valor('description'))}`,
        ...(esfuerzo ? [`model_reasoning_effort = ${JSON.stringify(esfuerzo)}`] : []),
        'sandbox_mode = "read-only"',
        `developer_instructions = '''`,
        `${escribe ? ADAPTACION : ''}${fm.cuerpo}'''`,
        '',
    ].join('\n'));
}

const overrides = JSON.parse(leer('.claude/settings.json')).skillOverrides ?? {};
for (const nombre of SKILLS_CODEX) {
    const fuente = `.claude/skills/${nombre}/SKILL.md`;
    const fm = frontmatter(fuente);
    if (fm.valor('name') !== nombre) throw new Error(`${fuente}: name distinto de la carpeta`);
    esperados.set(`.agents/skills/${nombre}/SKILL.md`, [
        '---', fm.lineas.name, fm.lineas.description, '---', '',
        `<!-- ${MARCA}: no editar a mano. Fuente única: ${fuente} -->`, '',
        `# ${nombre} (registro para Codex)`, '',
        `Esta skill tiene una sola fuente: \`${fuente}\`. Antes de aplicarla, leé ese archivo completo y seguilo; las rutas`,
        `relativas que mencione se resuelven desde \`.claude/skills/${nombre}/\`.`, '',
        'Si la skill indica editar archivos, commitear o integrar, rige `AGENTS.md` → "Autonomía y autorizaciones": con Claude',
        'como interlocutor, Codex solo revisa; con Codex como interlocutor, la escritura se delega a Claude ("Coordinación Codex → Claude Code").',
        '',
    ].join('\n'));
    if (overrides[nombre] === 'user-invocable-only' || fm.valor('disable-model-invocation') === 'true') {
        esperados.set(`.agents/skills/${nombre}/agents/openai.yaml`,
            `# ${MARCA}: en Claude la skill es manual, en Codex también.\npolicy:\n  allow_implicit_invocation: false\n`);
    }
}

// Generados que ya no corresponden (fuente borrada o skill quitada de la lista).
const sobrantes = [];
for (const f of existsSync(join(raiz, '.codex/agents')) ? readdirSync(join(raiz, '.codex/agents')) : []) {
    if (!esperados.has(`.codex/agents/${f}`)) sobrantes.push(`.codex/agents/${f}`);
}
for (const d of readdirSync(join(raiz, '.agents/skills'))) {
    for (const f of [`.agents/skills/${d}/SKILL.md`, `.agents/skills/${d}/agents/openai.yaml`]) {
        if (existsSync(join(raiz, f)) && !esperados.has(f) && leer(f).includes(MARCA)) sobrantes.push(f);
    }
}

const distintos = [...esperados].filter(([ruta, contenido]) => !existsSync(join(raiz, ruta)) || leer(ruta) !== contenido).map(([ruta]) => ruta);
if (check) {
    if (distintos.length || sobrantes.length) {
        console.error(`Configuración de Codex desincronizada. Ejecutar: node scripts/agentes/sincronizar-codex.mjs\n${[...distintos, ...sobrantes].map((r) => `  ${r}`).join('\n')}`);
        process.exitCode = 1;
    } else {
        console.log(`Configuración de Codex sincronizada (${esperados.size} archivos).`);
    }
} else {
    for (const ruta of distintos) {
        mkdirSync(dirname(join(raiz, ruta)), { recursive: true });
        // .md se versiona con CRLF en el checkout (.gitattributes); el resto, con el fin de línea de Git.
        writeFileSync(join(raiz, ruta), ruta.endsWith('.md') ? esperados.get(ruta).replace(/\n/g, '\r\n') : esperados.get(ruta));
    }
    for (const ruta of sobrantes) rmSync(join(raiz, ruta));
    console.log(`Escritos ${distintos.length}, retirados ${sobrantes.length}, sin cambios ${esperados.size - distintos.length}.`);
}
