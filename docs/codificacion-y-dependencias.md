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
| Inicio | 56 | 2 | 30 | 23 | 1 |
| Parches transitivos (2026-12) | 40 | 0 | 17 | 22 | 1 |
| Sin `unlighthouse` (2026-12-14) | 0 | 0 | 0 | 0 | 0 |

Los 40 avisos restantes colgaban de `unlighthouse`, una auditoría manual que no corría en CI, en ningún script ni en producción: se retiró junto con su configuración. El resto del árbol conserva las mismas versiones y el CSS generado es idéntico. `.gitignore` sigue excluyendo `.env.unlighthouse`, porque puede quedar una copia local con credenciales.

### Decisiones pendientes

- `@playwright/test` y `playwright` 1.61.1 a 1.66: cambia el navegador requerido; hacerlo como cambio propio, con CI completo.
- Tailwind 4.2.2 a 4.3: versión fijada; requiere comparar el CSS (ver `AGENTS.md`).
