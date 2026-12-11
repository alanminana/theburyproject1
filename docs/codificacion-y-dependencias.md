# Codificación de archivos y dependencias npm

Estado al 2026-12-11.

## Codificación

- Los fuentes propios son UTF-8 (`.editorconfig`). Los `.ps1` con caracteres no ASCII van con BOM, porque Windows PowerShell 5.1 los lee como ANSI si no lo tienen.
- Los fines de línea los define `.gitattributes`. No se agregan ni se quitan BOM en forma masiva. Un editor que aplique `charset = utf-8` puede quitar el BOM de un archivo al guardarlo: revisar el diff.
- `CodificacionArchivosTests` falla si aparece un archivo que no sea UTF-8, el carácter U+FFFD o texto doblemente codificado.
- Los `.sql` sin BOM con literales acentuados se ejecutan con `sqlcmd -f 65001`.
- Fuera de la guarda: `contexto-nuevo-chat-claude.txt` (volcado versionado, en cp1252) y `TheBuryProyect.Tests/artifacts/` (salidas de compilación versionadas). Conviene evaluar si se retiran del repositorio.

## Dependencias npm

### Exposición

Todo npm es herramienta de desarrollo. `.dockerignore` excluye `package.json`, `package-lock.json` y `node_modules`, y la imagen final solo contiene la publicación .NET. Al navegador llega `wwwroot/css/tailwind.css`, generado y versionado; ningún paquete npm. `npm audit --omit=dev` informa 0 vulnerabilidades.

### `npm audit`

| Momento | Total | Crítica | Alta | Moderada | Baja |
|---|---|---|---|---|---|
| Antes | 56 | 2 | 30 | 23 | 1 |
| Después | 40 | 0 | 17 | 22 | 1 |

Se actualizó solo `package-lock.json`, con subidas patch o minor de dependencias transitivas. Entre ellas: `shell-quote` (GHSA-w7jw-789q-3m8p), `cross-spawn`, `source-map-js` (GHSA-68fv-2mgg-jv7q), `postcss`, `node-forge`, `ws`, `vue`, `@tiptap/*`, `markdown-it` y `prosemirror-view`. Las versiones directas no cambiaron y el CSS generado es idéntico.

`npm audit fix` (aun sin `--force`) no es recomendable en este árbol: sube versiones mayores transitivas (`zod` 3 a 4, `puppeteer` 24 a 26, `framer-motion` 12 a 15, entre otras).

### Lo que queda

Todo cuelga de `unlighthouse` (auditoría manual; no corre en CI ni en producción):

- Requieren `unlighthouse` 0.20.0, cambio incompatible: `extract-zip` (GHSA-jmr9-qjv8-65gv, GHSA-7pqw-9j4j-h8q3), `basic-ftp` (GHSA-c475-qrg2-pj4r, GHSA-5pm8-86m8-9m6r, GHSA-r4jh-29pc-gfqr), `proxy-agent`, `get-uri`.
- El resto (`vite`, `lighthouse`, `puppeteer`, `zod`, `@sentry/*`, `@opentelemetry/*`, `@nuxt/*`, `esbuild`, `minimatch`) solo se resuelve arrastrando cambios mayores o de series 0.x. `vite` afecta a su servidor de desarrollo, que el proyecto no usa.

Mientras tanto: usar `unlighthouse` solo contra instancias locales o de prueba.

### Decisiones pendientes

- Actualizar `unlighthouse` a 0.20 o retirarlo.
- `@playwright/test` y `playwright` 1.61.1 a 1.66: cambia el navegador requerido; hacerlo como cambio propio, con CI completo.
- Tailwind 4.2.2 a 4.3: versión fijada; requiere comparar el CSS (ver `AGENTS.md`).
- `playwright` figura en `dependencies`; correspondería `devDependencies`.
