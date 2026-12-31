using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.ImportacionMaestros;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Motor de las planillas que modifican registros existentes (corrección de Calidad de datos y «Cambiar datos»): arma la
    /// planilla, lee la que se sube (Excel o CSV), prepara la vista previa (lote <see cref="EstadoImportacionLote.Simulado"/>) y
    /// la aplica fila por fila.
    /// <list type="bullet">
    /// <item>Cada fila lleva una firma (Data Protection, una por tipo de planilla) con el maestro, el Id y la huella de los
    /// valores que se pueden cambiar: una fila alterada, de otro maestro o de un registro que cambió después no se aplica.</item>
    /// <item>Una celda vacía no cambia nada. Solo hay columnas de la definición de cada maestro (<see cref="PlantillaCorreccion"/>):
    /// nunca límites, saldos, stock ni permisos. No crea registros.</item>
    /// <item>Cada fila se guarda con el servicio del maestro, con su control de versión: pasa por las mismas reglas que la
    /// edición en pantalla, y al terminar se revalidan sus datos a completar.</item>
    /// <item>Una vista previa se aplica una sola vez (pasa de Simulado a En curso de forma atómica) y solo quien la preparó.</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        public const int MaximoFilas = 5000;
        public const int MaximoLargoCelda = 2000;
        private const int LoteCarga = 1000;
        private const int LargoMensaje = 1000;

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

        private readonly AppDbContext _db;
        private readonly IReadOnlyDictionary<ModoPlanilla, IDataProtector> _firmas;
        private readonly IServiceProvider _servicios;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly ILogger<PlanillaService> _logger;

        public PlanillaService(
            AppDbContext db, IDataProtectionProvider dataProtection, IServiceProvider servicios,
            ISeguridadAuditoriaService auditoria, ILogger<PlanillaService> logger)
        {
            _db = db;
            _firmas = PerfilPlanilla.Todos.ToDictionary(p => p.Modo, p => dataProtection.CreateProtector(p.PropositoFirma));
            _firmaPrecios = dataProtection.CreateProtector(PropositoFirmaPrecios);
            _firmaLista = dataProtection.CreateProtector(PropositoFirmaLista);
            _firmaStock = dataProtection.CreateProtector(PropositoFirmaStock);
            _servicios = servicios;
            _auditoria = auditoria;
            _logger = logger;
        }

        // ---- Planilla para descargar --------------------------------------------------------------------------------------

        /// <summary>
        /// La planilla de los registros pedidos, en ese orden: referencia, (en Calidad) qué falta, columnas que se pueden cambiar y
        /// la firma. Un Id que ya no existe se omite.
        /// </summary>
        public async Task<ContenidoPlanilla> ArmarAsync(
            PerfilPlanilla perfil, EntidadMaestra entidad, IReadOnlyList<int> ids, IReadOnlyDictionary<int, string>? problemas,
            CancellationToken ct = default)
        {
            // La planilla única tiene sus propias columnas (claves, «solo al crear», Estado): la arma ArmarUnicaAsync.
            if (perfil.Modo == ModoPlanilla.Unica)
                return await ArmarUnicaAsync(entidad, ids, vacia: false, ct);
            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = perfil.Campos(entidad);
            var actuales = await CargarAsync(plantilla, ids, ct);
            var identificacion = perfil.Identificacion(entidad);
            // El contexto solo hace falta para las listas de valores válidos.
            var ctx = new ContextoCorreccion();
            if (campos.Any(c => c.Lista != null))
                await plantilla.CargarContextoAsync(_db, ctx, ct);

            var filas = new List<IReadOnlyList<string>>(ids.Count);
            foreach (var id in ids)
            {
                if (!actuales.TryGetValue(id, out var actual))
                    continue;
                var celdas = identificacion.Select(c => c.Valor(actual)).ToList();
                if (perfil.Modo == ModoPlanilla.Calidad)
                    celdas.Add(problemas?.GetValueOrDefault(id) ?? string.Empty);
                celdas.AddRange(campos.Select(c => actual.Valores[c.Clave]));
                celdas.Add(Firmar(perfil, entidad, campos, actual));
                filas.Add(celdas);
            }

            var columnas = Columnas(perfil, entidad);

            var listas = campos.Where(c => c.Lista != null).Select(c => c.Lista!).Distinct()
                .ToDictionary(l => l, l => plantilla.ValoresLista(l, ctx), StringComparer.Ordinal);

            return new ContenidoPlanilla(
                $"{(perfil.Modo == ModoPlanilla.Calidad ? "Corregir" : "Cambiar datos de")} {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}",
                columnas, filas, Pasos(perfil), listas, Proteger: true);
        }

        /// <summary>
        /// Las columnas de la planilla del maestro, en orden: referencia, (en Calidad) qué falta, las que se pueden cambiar y la firma.
        /// Las usan la planilla y su diccionario (<see cref="DiccionarioPlanillas"/>).
        /// </summary>
        public static IReadOnlyList<ColumnaPlanilla> Columnas(PerfilPlanilla perfil, EntidadMaestra entidad)
        {
            if (perfil.Modo == ModoPlanilla.Unica)
                return PlanillaUnica.ColumnasPlanilla(entidad);
            var columnas = perfil.Identificacion(entidad).Select(c => new ColumnaPlanilla(c.Encabezado, c.Tipo, Ayuda: "De referencia: no la cambies.")).ToList();
            if (perfil.Modo == ModoPlanilla.Calidad)
                columnas.Add(new ColumnaPlanilla(PerfilPlanilla.EncabezadoProblemas, Ayuda: "Lo que hay que completar o revisar en el registro."));
            columnas.AddRange(perfil.Campos(entidad).Select(c => new ColumnaPlanilla(c.Encabezado, TipoColumna(c), Editable: true, c.Lista, c.Ayuda)));
            columnas.Add(new ColumnaPlanilla(PerfilPlanilla.EncabezadoControl, TipoColumnaPlanilla.Control));
            return columnas;
        }

        internal static TipoColumnaPlanilla TipoColumna(CampoCorreccion campo) => campo.Tipo switch
        {
            TipoCampoCorreccion.Importe or TipoCampoCorreccion.Cantidad => TipoColumnaPlanilla.Numero,
            TipoCampoCorreccion.Fecha => TipoColumnaPlanilla.Fecha,
            _ => TipoColumnaPlanilla.Texto,
        };

        private static IReadOnlyList<string> Pasos(PerfilPlanilla perfil) =>
        [
            "1. En la hoja «Datos», cambiá solo las columnas con el título amarillo. Las grises son de referencia.",
            "2. Una celda vacía no cambia nada: para dejar un dato como está, no lo toques o borralo.",
            "3. No agregues, quites ni muevas columnas, y no cambies el Id. Podés borrar las filas que no vas a cambiar.",
            "4. Guardá el archivo (Excel o CSV) y subilo en la misma pantalla. Antes de cambiar nada vas a ver una vista previa.",
            "5. Si alguien cambió un registro después de que descargaste la planilla, esa fila no se aplica: descargala de nuevo.",
            perfil.Modo == ModoPlanilla.Datos
                ? "6. En «Activo», NO deja de usarse el registro (no se borra) y SI lo vuelve a habilitar."
                : "6. Esta planilla solo completa o corrige datos: no cambia el estado de ningún registro.",
        ];

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla y arma la vista previa sin cambiar ningún maestro: guarda el lote en estado
        /// <see cref="EstadoImportacionLote.Simulado"/> con una fila por renglón. Devuelve el Id del lote o el motivo por el que
        /// el archivo no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararAsync(
            PerfilPlanilla perfil, EntidadMaestra entidad, string? nombreArchivo, Stream contenido, string? usuario,
            PermisosCorreccion permisos, CancellationToken ct = default)
        {
            // La planilla única crea y modifica, con otras columnas: la lee PrepararUnicaAsync.
            if (perfil.Modo == ModoPlanilla.Unica)
                return (null, MensajeSoloUnica);
            if (!permisos.EditarEntidad)
                return (null, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");

            var bytes = await LeerHastaAsync(contenido, perfil.MaximoBytes, ct);
            if (bytes == null)
                return (null, $"El archivo pasa de {perfil.MaximoEnTexto}. Descargá una planilla más chica (filtrá antes) y volvé a subirla.");

            var (hoja, errorLectura) = await LectorPlanilla.LeerAsync(bytes, MaximoFilas, ct);
            if (hoja == null)
                return (null, errorLectura);

            var encabezado = hoja.Filas[0].Celdas.Select(c => c.Trim()).ToList();
            var esperado = perfil.Encabezados(entidad);
            // Una planilla bajada antes de sumarse columnas (los códigos de área del cliente) se sube igual: sin esas celdas.
            var anterior = perfil.EncabezadosAnteriores(entidad);
            var deAntes = anterior != null && encabezado.SequenceEqual(anterior, StringComparer.Ordinal);
            if (!deAntes && !encabezado.SequenceEqual(esperado, StringComparer.Ordinal))
                return (null, OtraPlanilla(perfil, entidad, encabezado)
                    ?? "Las columnas no coinciden con la planilla descargada. Descargala de nuevo y no agregues, quites ni muevas columnas "
                       + "(guardala como libro de Excel o como CSV separado por punto y coma).");

            var datos = hoja.Filas.Skip(1).Select(f => deAntes ? AlEncabezadoActual(f, anterior!, esperado) : f).ToList();
            if (datos.Count == 0)
                return (null, "La planilla no tiene filas.");
            if (datos.Count > MaximoFilas)
                return (null, $"La planilla tiene {datos.Count:N0} filas; el máximo es {MaximoFilas:N0}. Filtrá antes de descargarla.");

            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = perfil.Campos(entidad);
            var ctx = new ContextoCorreccion();
            await plantilla.CargarContextoAsync(_db, ctx, ct);

            var filasLeidas = datos.Select(f => LeerFila(perfil, entidad, esperado, f)).ToList();
            MarcarRepetidas(filasLeidas);

            var ids = filasLeidas.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var actuales = await CargarAsync(plantilla, ids, ct);
            if (deAntes)
                ActualizarVersionAnterior(filasLeidas, actuales, perfil.CamposAnteriores(entidad)!, campos);
            var desde = perfil.Encabezados(entidad).Count - campos.Count - 1;
            InterpretarModificaciones(perfil, entidad, plantilla, campos, Enumerable.Range(desde, campos.Count).ToList(), ctx, filasLeidas,
                actuales, hoja.Ansi, permisos);

            var aModificar = filasLeidas.Where(f => f.Errores.Count == 0 && f.Cambios.Count > 0).ToList();
            await PreverAsync(perfil, entidad, plantilla, ctx, actuales, aModificar, ct);

            var items = new List<ImportacionLoteItem>();
            foreach (var fila in filasLeidas)
            {
                var accion = fila.Errores.Count > 0
                    ? fila.Accion ?? AccionImportacionItem.Error
                    : fila.Cambios.Count > 0 ? AccionImportacionItem.Modificar : AccionImportacionItem.SinCambios;
                items.Add(new ImportacionLoteItem
                {
                    Fila = fila.Numero,
                    EntidadTipo = entidad,
                    EntidadId = fila.Id,
                    Accion = accion,
                    Mensaje = Mensaje(fila.Errores.Concat(fila.Avisos)),
                    CambiosJson = JsonSerializer.Serialize(
                        new DetalleFilaCorreccion(fila.Nombre ?? string.Empty, accion == AccionImportacionItem.Modificar ? fila.Cambios : [],
                            fila.Resuelve, fila.Aparece), Json),
                    VersionEsperada = fila.Version.Length > 0 ? fila.Version : null,
                });
            }

            var ahora = DateTime.UtcNow;
            var lote = new ImportacionLote
            {
                Tipo = perfil.TipoLote,
                Estado = EstadoImportacionLote.Simulado,
                Entidad = entidad,
                ArchivoNombre = Recortar(Path.GetFileName(nombreArchivo ?? string.Empty), 260),
                ArchivoHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                Usuario = usuario,
                Inicio = ahora,
                Fin = ahora,
                TotalFilas = items.Count,
                Modificados = items.Count(i => i.Accion == AccionImportacionItem.Modificar),
                SinCambios = items.Count(i => i.Accion == AccionImportacionItem.SinCambios),
                Conflictos = items.Count(i => i.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado),
                Errores = items.Count(i => i.Accion == AccionImportacionItem.Error),
                Items = items,
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de planilla {LoteId} ({Modo}, {Entidad}): {Filas} filas, {Modificar} a modificar, {Errores} con error, {Conflictos} con conflicto",
                lote.Id, perfil.Modo, entidad, lote.TotalFilas, lote.Modificados, lote.Errores, lote.Conflictos);
            return (lote.Id, null);
        }

        /// <summary>Un registro una sola vez: dos filas del mismo registro no se aplican (no se sabe cuál vale).</summary>
        private static void MarcarRepetidas(IEnumerable<FilaLeida> filas)
        {
            foreach (var grupo in filas.Where(f => f.Id != null).GroupBy(f => f.Id!.Value).Where(g => g.Count() > 1))
            {
                var numeros = string.Join(", ", grupo.Select(f => f.Numero));
                foreach (var f in grupo)
                    f.Errores.Add($"El registro está más de una vez en la planilla (filas {numeros}).");
            }
        }

        /// <summary>
        /// Lo que cambia cada fila que modifica un registro existente, la misma lectura para Calidad de datos, «Cambiar datos» y las
        /// filas de la planilla única que modifican: compara cada celda con el valor de hoy (una celda vacía no cambia nada), la lee con
        /// la plantilla del maestro, controla la versión de la fila y sus reglas entre columnas, y marca un mismo CUIT nuevo en dos
        /// filas. Las filas sin Id o con errores de lectura no se tocan.
        /// </summary>
        /// <param name="posiciones">Dónde está, en las celdas de la fila, cada uno de <paramref name="campos"/>.</param>
        /// <param name="revisar">Lo propio de la planilla única, con el registro ya encontrado y antes de comparar las celdas.</param>
        private static void InterpretarModificaciones(
            PerfilPlanilla perfil, EntidadMaestra entidad, PlantillaCorreccion plantilla, IReadOnlyList<CampoCorreccion> campos,
            IReadOnlyList<int> posiciones, ContextoCorreccion ctx, IReadOnlyList<FilaLeida> filas,
            IReadOnlyDictionary<int, RegistroCorregible> actuales, bool ansi, PermisosCorreccion permisos,
            Action<FilaLeida, RegistroCorregible>? revisar = null)
        {
            var nuevosCuit = new Dictionary<string, List<FilaLeida>>(StringComparer.Ordinal);
            foreach (var fila in filas)
            {
                if (fila.Id is not { } id || fila.Errores.Count > 0)
                    continue;
                if (!actuales.TryGetValue(id, out var actual))
                {
                    fila.Accion = AccionImportacionItem.NoEncontrado;
                    fila.Errores.Add("El registro ya no existe o fue dado de baja.");
                    continue;
                }
                fila.Nombre = actual.Nombre;
                // La versión se controla después de ver qué cambia: una fila que ya tiene los valores de hoy (por ejemplo, una
                // planilla que se vuelve a subir después de aplicarla) no pisa nada y queda sin cambios.
                var cambioDespues = !Huella(campos, actual).AsSpan().SequenceEqual(fila.Version);
                revisar?.Invoke(fila, actual);

                ctx.CambiosFila = fila.Cambios;
                for (var k = 0; k < campos.Count; k++)
                {
                    var campo = campos[k];
                    var celda = fila.Celdas[posiciones[k]].Trim();
                    if (celda.Length == 0)
                        continue;
                    var valorActual = actual.Valores[campo.Clave];
                    // Guardada por Excel en ANSI, una celda que nadie tocó vuelve con «?» en lugar de lo que no entra en 1252.
                    if (ansi && celda == LectorPlanilla.ComoAnsi(valorActual).Trim())
                        continue;
                    // Q-43 (planilla única): un valor provisional sobre otro provisional no cambia nada; sobre un dato real, la
                    // plantilla lo rechaza como siempre.
                    if (perfil.Modo == ModoPlanilla.Unica && EsProvisional(entidad, campo.Clave, celda) && EsProvisional(entidad, campo.Clave, valorActual))
                        continue;
                    if (campo.Tipo == TipoCampoCorreccion.Numero && PlantillaCorreccion.EsNotacionCientifica(celda))
                    {
                        fila.Avisos.Add($"{campo.Encabezado}: la planilla lo trae como número en notación científica («{celda}»), así que se dejó como estaba.");
                        continue;
                    }
                    if (plantilla.Igual(campo, celda, valorActual))
                        continue;

                    var leido = plantilla.Interpretar(campo, celda, actual, ctx);
                    if (leido.Error != null)
                    {
                        fila.Errores.Add($"{campo.Encabezado}: {leido.Error}");
                        continue;
                    }
                    if (leido.Aviso != null)
                        fila.Avisos.Add($"{campo.Encabezado}: {leido.Aviso}");
                    if (leido.Valor == null || plantilla.Igual(campo, leido.Valor, valorActual))
                        continue;
                    if (campo.EsImporte && !permisos.CambiarImportes)
                    {
                        fila.Errores.Add($"{campo.Encabezado}: tu rol no permite cambiar costos ni precios (permiso «Aplicar cambio» de Precios).");
                        continue;
                    }
                    fila.Cambios.Add(new CambioCampo(campo.Clave, campo.Encabezado, valorActual, leido.Valor));
                }
                if (cambioDespues && (fila.Cambios.Count > 0 || fila.Errores.Count > 0))
                {
                    fila.Cambios.Clear();
                    fila.Errores.Clear();
                    fila.Avisos.Clear();
                    fila.Accion = AccionImportacionItem.ConflictoVersion;
                    fila.Errores.Add("Se modificó después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.");
                    continue;
                }
                foreach (var cuit in fila.Cambios.Where(c => c.Clave == "Cuit"))
                {
                    if (!nuevosCuit.TryGetValue(cuit.Despues, out var conEseCuit))
                        nuevosCuit[cuit.Despues] = conEseCuit = new List<FilaLeida>();
                    conEseCuit.Add(fila);
                }
                if (fila.Errores.Count == 0 && fila.Cambios.Count > 0)
                    fila.Errores.AddRange(plantilla.RevisarFila(actual, fila.Cambios, ctx));
            }
            ctx.CambiosFila = [];

            foreach (var (cuit, conEseCuit) in nuevosCuit.Where(p => p.Value.Count > 1))
                foreach (var f in conEseCuit)
                    f.Errores.Add($"CUIT: el mismo CUIT ({ValoresProvisionales.CuitParaMostrar(cuit)}) está en las filas {string.Join(", ", conEseCuit.Select(x => x.Numero))}.");
        }

        /// <summary>
        /// Q-43: el valor provisional de un campo (CUIT del proveedor, domicilio del cliente, teléfono con área 000 y la condición
        /// frente al IVA pendiente), tal como lo muestra la planilla.
        /// </summary>
        private static bool EsProvisional(EntidadMaestra entidad, string clave, string valor) => (entidad, clave) switch
        {
            (EntidadMaestra.Cliente, "CodigoArea" or "CodigoAreaAlternativo") => ValoresProvisionales.EsCodigoAreaProvisional(valor),
            (EntidadMaestra.Proveedor, "Cuit") => ValoresProvisionales.EsCuitProvisional(PlantillaCorreccion.Digitos(valor)),
            (EntidadMaestra.Cliente, "Domicilio") => ValoresProvisionales.EsDomicilioProvisional(valor),
            (EntidadMaestra.Cliente, "CondicionIva") =>
                string.Equals(valor.Trim(), CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar), StringComparison.OrdinalIgnoreCase),
            (EntidadMaestra.Cliente or EntidadMaestra.Proveedor, _) when clave.StartsWith("Telefono", StringComparison.Ordinal) =>
                ValoresProvisionales.TieneAreaProvisional(valor),
            _ => false,
        };

        /// <summary>Si el encabezado es el de otro maestro o de otro tipo de planilla, dónde se sube.</summary>
        private static string? OtraPlanilla(PerfilPlanilla perfil, EntidadMaestra entidad, IReadOnlyList<string> encabezado)
        {
            foreach (var otroPerfil in PerfilPlanilla.Todos)
                foreach (var otra in otroPerfil.Entidades)
                {
                    if ((otroPerfil == perfil && otra == entidad) || !otroPerfil.EsEncabezado(otra, encabezado))
                        continue;
                    if (otroPerfil == perfil && perfil.Modo == ModoPlanilla.Calidad)
                        return $"Esta planilla es de {CalidadDatosUi.Plural(otra).ToLowerInvariant()}: subila desde la pestaña {CalidadDatosUi.Plural(otra)}.";
                    // «Cambiar datos» ya no se sube (Q-43): se reemplazó por «Subir planilla».
                    if (otroPerfil.Modo == ModoPlanilla.Datos)
                        return $"Es la planilla de antes, de {CalidadDatosUi.Plural(otra).ToLowerInvariant()}: bajá la nueva desde "
                               + $"{PlanillasUi.DondeSeImporta(otra)}.";
                    return $"Esta planilla es de {CalidadDatosUi.Plural(otra).ToLowerInvariant()}"
                           + (otroPerfil.Modo == ModoPlanilla.Calidad ? " (corrección de Calidad de datos)" : "")
                           + $": subila desde {otroPerfil.DondeSeSube(otra)}.";
                }
            return null;
        }

        /// <summary>
        /// Con los cambios aplicados en memoria, qué datos a completar se resolverían y cuáles aparecerían. En Calidad de datos
        /// «antes» son las inconsistencias abiertas (las que la planilla corrige); en «Cambiar datos», lo que le falta hoy al
        /// registro: puede no haberse diagnosticado nunca, y lo que ya faltaba no lo causa el cambio.
        /// </summary>
        private async Task PreverAsync(
            PerfilPlanilla perfil, EntidadMaestra entidad, PlantillaCorreccion plantilla, ContextoCorreccion ctx,
            IReadOnlyDictionary<int, RegistroCorregible> actuales, IReadOnlyList<FilaLeida> filas, CancellationToken ct)
        {
            if (filas.Count == 0)
                return;
            var ids = filas.Select(f => f.Id!.Value).ToList();
            var abiertas = new Dictionary<int, HashSet<string>>();
            foreach (var tanda in perfil.Modo == ModoPlanilla.Calidad ? ids.Chunk(LoteCarga) : [])
            {
                var lista = await _db.InconsistenciasDatos.AsNoTracking()
                    .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta && tanda.Contains(i.EntidadId))
                    .Select(i => new { i.EntidadId, i.Regla, i.Campo })
                    .ToListAsync(ct);
                foreach (var i in lista)
                {
                    if (!abiertas.TryGetValue(i.EntidadId, out var reglas))
                        abiertas[i.EntidadId] = reglas = new HashSet<string>(StringComparer.Ordinal);
                    reglas.Add(CatalogoReglasCalidad.Clave(i.Regla, i.Campo));
                }
            }

            var evaluacion = new ContextoEvaluacion();
            await RevalidadorCalidad.CargarContextoAsync(_db, entidad, ids.ToHashSet(), evaluacion, ct);
            foreach (var fila in filas)
            {
                var actual = actuales[fila.Id!.Value];
                var antes = perfil.Modo == ModoPlanilla.Calidad
                    ? abiertas.GetValueOrDefault(actual.Id) ?? []
                    : plantilla.Evaluar(actual.Entidad, evaluacion).Select(h => CatalogoReglasCalidad.Clave(h.Regla, h.Campo)).ToHashSet(StringComparer.Ordinal);
                plantilla.Asignar(actual.Entidad, fila.Cambios, ctx);
                var despues = plantilla.Evaluar(actual.Entidad, evaluacion).Select(h => CatalogoReglasCalidad.Clave(h.Regla, h.Campo)).ToHashSet(StringComparer.Ordinal);
                fila.Resuelve.AddRange(antes.Where(r => !despues.Contains(r)).Order(StringComparer.Ordinal));
                fila.Aparece.AddRange(despues.Where(r => !antes.Contains(r)).Order(StringComparer.Ordinal));
            }
        }

        // ---- Aplicar y descartar ------------------------------------------------------------------------------------------

        /// <summary>
        /// Aplica la vista previa: una sola vez (el lote pasa de Simulado a En curso de forma atómica) y solo quien la preparó.
        /// Cada fila vuelve a controlar la versión del registro y se guarda con el servicio del maestro; una fila que falla no
        /// frena a las demás. Devuelve el resultado o el motivo por el que no se aplicó nada.
        /// </summary>
        public async Task<(ImportacionLote? Lote, string? Error)> AplicarAsync(
            PerfilPlanilla perfil, int loteId, string? usuario, PermisosCorreccion permisos, CancellationToken ct = default)
        {
            if (perfil.Modo == ModoPlanilla.Unica)
                return (null, MensajeSoloUnica);
            var lote = await BuscarLoteAsync(perfil, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (null, "No se encontró la vista previa.");
            if (!permisos.EditarEntidad)
                return (null, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");

            var tomado = await _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == EstadoImportacionLote.Simulado)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Estado, EstadoImportacionLote.EnCurso), ct);
            if (tomado == 0)
                return (null, "Esta vista previa ya se aplicó o se descartó.");

            // Tomado el lote, se termina aunque se cierre la pestaña: los servicios no se cancelan a mitad de una fila y un
            // corte acá dejaría filas guardadas sin marcar o el lote «aplicándose» para siempre.
            var sinCorte = CancellationToken.None;
            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = perfil.Campos(entidad);

            var aplicados = new HashSet<int>();
            var estado = EstadoImportacionLote.Aplicado;
            // Cada guardado no revalida por su cuenta (con 5000 filas serían 5000 lecturas del maestro): se revalida una vez
            // al final, solo lo aplicado.
            _db.RevalidacionCalidadSuspendida = true;
            try
            {
                var filas = await _db.ImportacionLoteItems.AsNoTracking()
                    .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar)
                    .OrderBy(i => i.Fila)
                    .ToListAsync(sinCorte);
                var ctx = new ContextoCorreccion
                {
                    SoloUbicacion = lote.SistemaOrigen == OrigenCorreccionLocalidades && entidad == EntidadMaestra.Cliente,
                };
                await plantilla.CargarContextoAsync(_db, ctx, sinCorte);
                foreach (var item in filas)
                {
                    var (accion, mensaje) = await AplicarFilaAsync(plantilla, campos, ctx, item, permisos, sinCorte);
                    _db.ChangeTracker.Clear();
                    if (accion == AccionImportacionItem.Modificar && item.EntidadId is { } aplicado)
                        aplicados.Add(aplicado);
                    await _db.ImportacionLoteItems
                        .Where(i => i.Id == item.Id)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(i => i.Accion, accion)
                            .SetProperty(i => i.Aplicado, accion == AccionImportacionItem.Modificar)
                            .SetProperty(i => i.Mensaje, mensaje ?? item.Mensaje), sinCorte);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La planilla {LoteId} se interrumpió", loteId);
                _db.ChangeTracker.Clear();
                estado = EstadoImportacionLote.Fallido;
                throw;
            }
            finally
            {
                _db.RevalidacionCalidadSuspendida = false;
                if (estado == EstadoImportacionLote.Fallido)
                {
                    // Lo que no se llegó a aplicar cuenta como error y lo dice: volver a subir la planilla aplica lo que falta (lo
                    // ya aplicado queda sin cambios).
                    await _db.ImportacionLoteItems
                        .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar && !i.Aplicado)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(i => i.Accion, AccionImportacionItem.Error)
                            .SetProperty(i => i.Mensaje, "La planilla se cortó antes de terminar: esta fila no se aplicó. Volvé a subirla para aplicar lo que falta."),
                            sinCorte);
                }
                await RevalidarAplicadosAsync(entidad, aplicados, usuario);
                var cerrado = await CerrarLoteAsync(loteId, estado, sinCorte);
                var (modulo, accionAuditoria) = perfil.Auditoria(entidad);
                await _auditoria.RegistrarEventoAsync(modulo, accionAuditoria, entidad.ToString(),
                    $"Planilla {loteId} {(estado == EstadoImportacionLote.Aplicado ? "aplicada" : "cortada antes de terminar")}: " +
                    $"{cerrado.Modificados} cambiados, {cerrado.Conflictos} con conflicto y {cerrado.Errores} con error.");
            }

            return (await _db.ImportacionLotes.AsNoTracking().FirstAsync(l => l.Id == loteId, sinCorte), null);
        }

        private async Task RevalidarAplicadosAsync(EntidadMaestra entidad, HashSet<int> aplicados, string? usuario)
        {
            if (aplicados.Count == 0)
                return;
            try
            {
                await RevalidadorCalidad.RevalidarAsync(_db, entidad, aplicados, OrigenInconsistencia.Edicion, usuario, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Lo cambiado ya quedó guardado: la revisión integral pone las inconsistencias al día.
                _logger.LogWarning(ex, "No se pudo revalidar lo aplicado por una planilla de {Entidad}", entidad);
                _db.ChangeTracker.Clear();
            }
        }

        private Task<(AccionImportacionItem Accion, string? Mensaje)> AplicarFilaAsync(
            PlantillaCorreccion plantilla, IReadOnlyList<CampoCorreccion> campos, ContextoCorreccion ctx, ImportacionLoteItem item,
            PermisosCorreccion permisos, CancellationToken ct)
        {
            _db.ChangeTracker.Clear();
            return AplicarCambiosAsync(plantilla, campos, ctx, item.EntidadId, item.VersionEsperada, Detalle(item).Cambios, permisos,
                item.Fila, item.ImportacionLoteId, ct);
        }

        /// <summary>
        /// Guarda los cambios de una fila en el registro <paramref name="id"/> con el servicio del maestro, si su huella sigue siendo
        /// <paramref name="version"/> y los cambios pasan las validaciones de hoy. No abre transacción: la del llamador, si hay.
        /// </summary>
        private async Task<(AccionImportacionItem Accion, string? Mensaje)> AplicarCambiosAsync(
            PlantillaCorreccion plantilla, IReadOnlyList<CampoCorreccion> campos, ContextoCorreccion ctx, int? entidadId, byte[]? version,
            IReadOnlyList<CambioCampo> cambios, PermisosCorreccion permisos, int? numeroFila, int loteId, CancellationToken ct)
        {
            if (entidadId is not { } id || cambios.Count == 0)
                return (AccionImportacionItem.SinCambios, null);

            var porClave = campos.ToDictionary(c => c.Clave);
            if (cambios.Any(c => porClave.TryGetValue(c.Clave, out var campo) && campo.EsImporte) && !permisos.CambiarImportes)
                return (AccionImportacionItem.Error, "Tu rol no permite cambiar costos ni precios (permiso «Aplicar cambio» de Precios).");

            var actuales = await plantilla.CargarAsync(_db, [id], ct);
            if (!actuales.TryGetValue(id, out var actual))
                return (AccionImportacionItem.NoEncontrado, "El registro ya no existe o fue dado de baja.");
            if (version == null || !Huella(campos, actual).AsSpan().SequenceEqual(version))
                return (AccionImportacionItem.ConflictoVersion, "Se modificó después de descargar la planilla: no se aplicó.");

            // Lo que valía en la vista previa se vuelve a controlar contra los datos de ahora (otro proveedor pudo tomar el CUIT).
            var errores = new List<string>();
            ctx.CambiosFila = cambios;
            foreach (var cambio in cambios)
            {
                if (!porClave.TryGetValue(cambio.Clave, out var campo))
                {
                    errores.Add($"Columna desconocida: {cambio.Encabezado}.");
                    continue;
                }
                var leido = plantilla.Interpretar(campo, cambio.Despues, actual, ctx);
                if (leido.Error != null)
                    errores.Add($"{campo.Encabezado}: {leido.Error}");
            }
            if (errores.Count == 0)
                errores.AddRange(plantilla.RevisarFila(actual, cambios, ctx));
            ctx.CambiosFila = [];
            if (errores.Count > 0)
                return (AccionImportacionItem.Error, Mensaje(errores));

            try
            {
                plantilla.Asignar(actual.Entidad, cambios, ctx);
                await plantilla.GuardarAsync(_servicios, actual.Entidad, ctx);
                return (AccionImportacionItem.Modificar, null);
            }
            // Una falla que revirtió la transacción del llamador no se atrapa en ninguna rama (ver TransaccionRevertida).
            catch (DbUpdateConcurrencyException) when (!TransaccionRevertida())
            {
                return (AccionImportacionItem.ConflictoVersion, "Se modificó mientras se aplicaba la planilla: no se aplicó.");
            }
            catch (InvalidOperationException ex) when (!ImportadorMaestrosService.EsFallaDeBase(ex))
            {
                // Una regla del servicio del maestro, antes de guardar: esa fila no se aplica.
                return (AccionImportacionItem.Error, Recortar(ex.Message, LargoMensaje));
            }
            catch (Exception ex) when ((ex is DbUpdateException or InvalidOperationException) && !TransaccionRevertida())
            {
                // Una falla de la base, incluida la que EF envuelve en InvalidOperationException, con la transacción todavía viva.
                _logger.LogWarning(ex, "La fila {Fila} de la planilla {LoteId} no se pudo guardar", numeroFila, loteId);
                return (AccionImportacionItem.Error, "No se pudo guardar este registro. Revisá los datos y probá de nuevo desde su pantalla.");
            }
        }

        /// <summary>
        /// La base revirtió por su cuenta la transacción en curso, por ejemplo en un deadlock. SqlClient la da por terminada («zombie»: su
        /// Connection queda en null), y los guardados siguientes correrían fuera de ella, cada uno confirmado al instante. Así la planilla
        /// única quedaría aplicada a medias, o su vista previa guardaría algo. Hay que cortar.
        /// «Cambiar datos» no abre transacción, así que sus filas siguen como antes.
        /// </summary>
        private bool TransaccionRevertida() =>
            _db.Database.CurrentTransaction is { } enCurso && enCurso.GetDbTransaction().Connection == null;

        private async Task<ImportacionLote> CerrarLoteAsync(int loteId, EstadoImportacionLote estado, CancellationToken ct)
        {
            var conteos = await _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId)
                .GroupBy(i => new { i.Accion, i.Aplicado })
                .Select(g => new { g.Key.Accion, g.Key.Aplicado, Cantidad = g.Count() })
                .ToListAsync(ct);
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, ct);
            lote.Estado = estado;
            lote.Fin = DateTime.UtcNow;
            lote.Modificados = conteos.Where(c => c.Aplicado).Sum(c => c.Cantidad);
            lote.SinCambios = conteos.Where(c => c.Accion == AccionImportacionItem.SinCambios).Sum(c => c.Cantidad);
            lote.Conflictos = conteos.Where(c => c.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado).Sum(c => c.Cantidad);
            lote.Errores = conteos.Where(c => c.Accion == AccionImportacionItem.Error).Sum(c => c.Cantidad);
            await _db.SaveChangesAsync(ct);
            return lote;
        }

        /// <summary>Descarta una vista previa sin aplicar. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarAsync(PerfilPlanilla perfil, int loteId, string? usuario, CancellationToken ct = default) =>
            DescartarAsync(perfil.TipoLote, loteId, usuario, ct);

        private async Task<bool> DescartarAsync(TipoImportacionLote tipo, int loteId, string? usuario, CancellationToken ct)
        {
            if (await BuscarLoteAsync(tipo, loteId, usuario, ct) == null)
                return false;
            return await _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == EstadoImportacionLote.Simulado)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Estado, EstadoImportacionLote.Descartado)
                    .SetProperty(l => l.Fin, DateTime.UtcNow), ct) > 0;
        }

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>El lote con sus filas, si es una planilla de este tipo y de este usuario.</summary>
        public async Task<CorreccionCalidadViewModel?> ObtenerAsync(PerfilPlanilla perfil, int loteId, string? usuario, CancellationToken ct = default)
        {
            // La planilla única también crea: la muestra ObtenerUnicaAsync.
            if (perfil.Modo == ModoPlanilla.Unica)
                return null;
            var lote = await BuscarLoteAsync(perfil, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var items = await _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId)
                .OrderBy(i => i.Fila)
                .ToListAsync(ct);
            return new CorreccionCalidadViewModel
            {
                Lote = lote,
                Entidad = entidad,
                Filas = items.Select(i =>
                {
                    var d = Detalle(i);
                    return new FilaCorreccionVista(i.Fila ?? 0, i.EntidadId, d.Nombre, i.Accion, i.Aplicado, d.Cambios,
                        d.Resuelve, d.Aparece, i.Mensaje);
                }).ToList(),
            };
        }

        /// <summary>Últimas planillas de este tipo del usuario en ese maestro (para retomarlas o ver su resultado).</summary>
        public async Task<IReadOnlyList<ImportacionLote>> UltimasAsync(
            PerfilPlanilla perfil, EntidadMaestra entidad, string? usuario, int cantidad, CancellationToken ct = default) =>
            await UltimasAsync(perfil.TipoLote, entidad, usuario, cantidad, ct);

        private async Task<IReadOnlyList<ImportacionLote>> UltimasAsync(
            TipoImportacionLote tipo, EntidadMaestra entidad, string? usuario, int cantidad, CancellationToken ct) =>
            await _db.ImportacionLotes.AsNoTracking()
                .Where(l => l.Tipo == tipo && l.Entidad == entidad && l.Usuario == usuario)
                .OrderByDescending(l => l.Id)
                .Take(cantidad)
                .ToListAsync(ct);

        private Task<ImportacionLote?> BuscarLoteAsync(PerfilPlanilla perfil, int loteId, string? usuario, CancellationToken ct) =>
            BuscarLoteAsync(perfil.TipoLote, loteId, usuario, ct);

        private Task<ImportacionLote?> BuscarLoteAsync(TipoImportacionLote tipo, int loteId, string? usuario, CancellationToken ct) =>
            _db.ImportacionLotes.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == loteId && l.Tipo == tipo && l.Usuario == usuario, ct);

        // ---- Filas de la planilla -----------------------------------------------------------------------------------------

        private sealed class FilaLeida
        {
            public required int Numero { get; init; }
            public required string[] Celdas { get; init; }
            public int? Id { get; set; }
            /// <summary>Planilla única: la fila no trae Id y se encontró el registro por su clave natural (código, documento, CUIT).</summary>
            public bool PorClave { get; set; }
            public byte[] Version { get; set; } = [];
            /// <summary>En las planillas de precios: los números de la firma (el Id del producto va último).</summary>
            public int[] Firma { get; set; } = [];
            public string? Nombre { get; set; }
            public AccionImportacionItem? Accion { get; set; }
            public List<string> Errores { get; } = new();
            public List<string> Avisos { get; } = new();
            public List<CambioCampo> Cambios { get; } = new();
            public List<string> Resuelve { get; } = new();
            public List<string> Aparece { get; } = new();
        }

        private FilaLeida LeerFila(PerfilPlanilla perfil, EntidadMaestra entidad, IReadOnlyList<string> encabezados, FilaPlanilla renglon)
        {
            var (numero, celdas, columnas) = (renglon.Numero, renglon.Celdas, encabezados.Count);
            if (celdas.Any(c => c.Length > MaximoLargoCelda))
            {
                // Ningún campo editable llega a este largo: no se procesa lo que no se va a usar.
                var larga = new FilaLeida { Numero = numero, Celdas = celdas };
                larga.Errores.Add($"La fila tiene una celda de más de {MaximoLargoCelda:N0} caracteres.");
                return larga;
            }
            var fila = new FilaLeida { Numero = numero, Celdas = celdas.Length < columnas ? [.. celdas, .. new string[columnas - celdas.Length].Select(_ => string.Empty)] : celdas };
            // Para ubicar la fila si tiene un error; si el registro se encuentra, se muestra su nombre actual.
            var posiciones = encabezados.ToList();
            var nombre = string.Join(", ", perfil.ColumnasNombre(entidad)
                .Select(columna => posiciones.IndexOf(columna))
                .Where(i => i >= 0 && i < fila.Celdas.Length)
                .Select(i => fila.Celdas[i].Trim())
                .Where(n => n.Length > 0));
            fila.Nombre = nombre.Length > 0 ? Recortar(nombre, 200) : null;
            if (celdas.Length > columnas)
            {
                fila.Errores.Add("La fila tiene más columnas que el encabezado.");
                return fila;
            }

            var control = LeerFirma(perfil, fila.Celdas[^1].Trim());
            if (control == null)
            {
                fila.Errores.Add($"La columna «{PerfilPlanilla.EncabezadoControl}» falta o fue modificada: descargá la planilla de nuevo.");
                return fila;
            }
            var (entidadFirmada, id, version) = control.Value;
            if (entidadFirmada != entidad)
            {
                fila.Errores.Add($"La fila es de {CalidadDatosUi.Plural(entidadFirmada).ToLowerInvariant()}, no de {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");
                return fila;
            }
            if (fila.Celdas[0].Trim() != id.ToString(CultureInfo.InvariantCulture))
            {
                fila.Errores.Add($"El Id no coincide con la columna «{PerfilPlanilla.EncabezadoControl}»: no cambies el Id.");
                return fila;
            }
            fila.Id = id;
            fila.Version = version;
            return fila;
        }

        /// <summary>
        /// Una fila de una planilla bajada antes de sumarse columnas, en las posiciones del encabezado de hoy: las columnas nuevas
        /// quedan vacías (no cambian nada) y lo que sobra a la derecha se conserva (la columna para corregir o una celda de más).
        /// </summary>
        private static FilaPlanilla AlEncabezadoActual(FilaPlanilla fila, IReadOnlyList<string> anterior, IReadOnlyList<string> actual)
        {
            var celdas = new List<string>(actual.Count + Math.Max(0, fila.Celdas.Length - anterior.Count));
            var k = 0;
            foreach (var encabezado in actual)
            {
                if (k < anterior.Count && anterior[k] == encabezado)
                {
                    celdas.Add(k < fila.Celdas.Length ? fila.Celdas[k] : string.Empty);
                    k++;
                }
                else
                    celdas.Add(string.Empty);
            }
            celdas.AddRange(fila.Celdas.Skip(anterior.Count));
            return fila with { Celdas = celdas.ToArray() };
        }

        /// <summary>
        /// La firma de una fila bajada antes de sumarse columnas lleva la huella de las columnas que tenía. Si coincide con el registro
        /// de hoy, la fila sigue valiendo y pasa a llevar la huella de las columnas de hoy, que es la que se controla al aplicar.
        /// </summary>
        private static void ActualizarVersionAnterior(
            IEnumerable<FilaLeida> filas, IReadOnlyDictionary<int, RegistroCorregible> actuales,
            IReadOnlyList<CampoCorreccion> anteriores, IReadOnlyList<CampoCorreccion> campos)
        {
            foreach (var fila in filas)
                if (fila.Id is { } id && !fila.PorClave && fila.Version.Length > 0 && actuales.TryGetValue(id, out var actual)
                    && Huella(anteriores, actual).AsSpan().SequenceEqual(fila.Version))
                    fila.Version = Huella(campos, actual);
        }

        private string Firmar(PerfilPlanilla perfil, EntidadMaestra entidad, IReadOnlyList<CampoCorreccion> campos, RegistroCorregible registro) =>
            _firmas[perfil.Modo].Protect($"{(int)entidad}|{registro.Id}|{Convert.ToBase64String(Huella(campos, registro))}");

        /// <summary>
        /// Huella de los valores que se pueden cambiar tal como se exportan: la fila sigue valiendo mientras nadie cambie esos
        /// campos, aunque el registro cambie por otro motivo (stock, puntaje, cotización). Al guardar, el servicio vuelve a
        /// controlar la RowVersion del registro recién leído.
        /// </summary>
        private static byte[] Huella(IReadOnlyList<CampoCorreccion> campos, RegistroCorregible registro) =>
            SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001F', campos.Select(c => registro.Valores[c.Clave]))));

        private (EntidadMaestra Entidad, int Id, byte[] Version)? LeerFirma(PerfilPlanilla perfil, string firma)
        {
            if (firma.Length == 0)
                return null;
            try
            {
                var partes = _firmas[perfil.Modo].Unprotect(firma).Split('|');
                if (partes.Length == 3
                    && int.TryParse(partes[0], out var entidad) && Enum.IsDefined((EntidadMaestra)entidad)
                    && int.TryParse(partes[1], out var id))
                    return ((EntidadMaestra)entidad, id, Convert.FromBase64String(partes[2]));
            }
            catch (CryptographicException)
            {
            }
            catch (FormatException)
            {
            }
            return null;
        }

        // ---- Auxiliares ---------------------------------------------------------------------------------------------------

        private async Task<Dictionary<int, RegistroCorregible>> CargarAsync(PlantillaCorreccion plantilla, IReadOnlyList<int> ids, CancellationToken ct)
        {
            var todos = new Dictionary<int, RegistroCorregible>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var (id, registro) in await plantilla.CargarAsync(_db, tanda, ct))
                    todos[id] = registro;
            return todos;
        }

        private static DetalleFilaCorreccion Detalle(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleFilaCorreccion>(item.CambiosJson, Json))
            ?? new DetalleFilaCorreccion(string.Empty, [], [], []);

        private static string? Mensaje(IEnumerable<string> partes)
        {
            var texto = string.Join(" ", partes);
            return texto.Length == 0 ? null : Recortar(texto, LargoMensaje);
        }

        private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : texto[..(largo - 1)] + "…";

        private static async Task<byte[]?> LeerHastaAsync(Stream contenido, long maximo, CancellationToken ct)
        {
            using var memoria = new MemoryStream();
            var buffer = new byte[81920];
            int leidos;
            while ((leidos = await contenido.ReadAsync(buffer, ct)) > 0)
            {
                if (memoria.Length + leidos > maximo)
                    return null;
                memoria.Write(buffer, 0, leidos);
            }
            return memoria.ToArray();
        }
    }
}
