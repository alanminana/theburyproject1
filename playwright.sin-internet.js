// @ts-check
/**
 * Los navegadores de prueba no salen a internet: todo lo que no sea la app bajo prueba va a un puerto cerrado. Una página que lleve a un servicio
 * verdadero (el «Conectar» de Mercado Libre, un CDN) falla en el acto en vez de llegar. Lo usan todas las configuraciones playwright*.config.js.
 */
const equipoLocal = ['127.0.0.1', 'localhost', '[::1]'];
const app = process.env.E2E_BASE_URL ? new URL(process.env.E2E_BASE_URL).hostname : equipoLocal[0];

module.exports = { proxy: { server: 'http://127.0.0.1:9', bypass: [...new Set([...equipoLocal, app])].join(',') } };
