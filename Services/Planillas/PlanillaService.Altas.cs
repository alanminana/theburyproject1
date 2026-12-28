using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.ImportacionMaestros;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Validation;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-003, la planilla de altas de un maestro (<see cref="AltasPlanilla"/>), y PLA-004, deshacer una planilla aplicada.
    /// <list type="bullet">
    /// <item>Se baja vacía (Excel o CSV, con «Instrucciones» y «Listas válidas») y se completa un registro por fila.</item>
    /// <item>Al subirla, la vista previa prueba el alta de cada fila con el alta de siempre (<see cref="AltaMaestros"/>: el formulario
    /// del maestro, su clave natural y el <c>CreateAsync</c> de su servicio) dentro de una transacción que se revierte: no se crea
    /// nada, pero se ve exactamente qué fila no pasa y por qué. Un código, CUIT o documento que ya existe es un conflicto: la planilla
    /// nunca modifica lo que ya existe.</item>
    /// <item>«Aplicar» crea todo junto o nada, una sola vez (el lote pasa de Simulado a En curso dentro de la transacción) y solo
    /// quien la subió. Si algo cambió desde la vista previa, no crea nada y lo dice en cada fila.</item>
    /// <item>«Deshacer» (Q-14) da de baja lo creado con el <c>DeleteAsync</c> de cada servicio, todo junto o nada: si un registro ya
    /// se usó (cualquier registro que lo referencia), no da de baja ninguno y lista cuáles lo impiden.</item>
    /// <item>«Deshacer» de «Cambiar datos» (Q-36) vuelve cada fila a sus valores de antes con el servicio del maestro, todo junto o
    /// nada: si una fila cambió después de aplicarla, no vuelve ninguna y lista cuáles lo impiden.</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        /// <summary>D5: con la dolarización activa los productos no se dan de alta por planilla (sus precios van en pesos).</summary>
        public const string MensajeAltaProductosDolarizada =
            "Con la dolarización activa los precios se cargan en dólares: los productos se dan de alta desde su pantalla, no con esta planilla (sus precios van en pesos).";

        private const string MensajeAltaFallida = "No se pudo aplicar la planilla y no se creó nada. Intentá de nuevo en unos minutos.";
        private const int MaximoBloqueosGuardados = 200;

        // ---- Plantilla vacía y filas para corregir ------------------------------------------------------------------------

        /// <summary>La planilla de altas vacía del maestro, con sus instrucciones y las listas de valores válidos.</summary>
        public async Task<ContenidoPlanilla> ArmarPlantillaAltaAsync(EntidadMaestra entidad, CancellationToken ct = default)
        {
            var columnas = AltasPlanilla.Columnas(entidad);
            return new ContenidoPlanilla(AltasPlanilla.Titulo(entidad), ColumnasAlta(columnas), [], AltasPlanilla.Pasos(entidad),
                await ListasAltaAsync(columnas, ct), Proteger: false) { FilasParaCompletar = MaximoFilas };
        }

        /// <summary>
        /// Las filas que no se pueden crear, con las celdas como vinieron y qué corregir en una última columna: se corrigen y la planilla
        /// se vuelve a subir tal cual (esa columna no se lee). Null si la planilla no es de este usuario o no tiene filas rechazadas.
        /// </summary>
        public async Task<ContenidoPlanilla?> ArmarErroresAltaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Alta, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var rechazadas = (await ItemsAsync(loteId, ct))
                .Where(i => i.Accion is AccionImportacionItem.Error or AccionImportacionItem.Conflicto)
                .ToList();
            if (rechazadas.Count == 0)
                return null;

            var columnas = AltasPlanilla.Columnas(entidad);
            var filas = rechazadas.Select(i =>
            {
                var detalle = DetalleAlta(i);
                var celdas = Enumerable.Range(0, columnas.Count).Select(c => c < detalle.Celdas.Length ? detalle.Celdas[c] : string.Empty).ToList();
                celdas.Add(string.Join(" ", detalle.Errores.Select(e => e.Texto)));
                return (IReadOnlyList<string>)celdas;
            }).ToList();
            var definicion = ColumnasAlta(columnas);
            definicion.Add(new ColumnaPlanilla(AltasPlanilla.EncabezadoCorregir,
                Ayuda: "Lo que hay que corregir en la fila. Podés dejar esta columna: al subir la planilla no se lee."));
            return new ContenidoPlanilla($"{AltasPlanilla.Titulo(entidad)}: filas para corregir", definicion, filas,
                AltasPlanilla.Pasos(entidad), await ListasAltaAsync(columnas, ct), Proteger: false) { FilasParaCompletar = MaximoFilas };
        }

        private static List<ColumnaPlanilla> ColumnasAlta(IReadOnlyList<ColumnaAlta> columnas) =>
            columnas.Select(c => new ColumnaPlanilla(c.Encabezado, c.Tipo, Editable: true, c.Lista, AltasPlanilla.Ayuda(c))).ToList();

        private Task<Dictionary<string, IReadOnlyList<ValorLista>>> ListasAltaAsync(IReadOnlyList<ColumnaAlta> columnas, CancellationToken ct) =>
            ListasAsync(columnas.Select(c => c.Lista), ct);

        /// <summary>Los valores válidos de cada lista nombrada (hoja «Listas válidas»): la de altas y la planilla única.</summary>
        private async Task<Dictionary<string, IReadOnlyList<ValorLista>>> ListasAsync(IEnumerable<string?> listasDeColumnas, CancellationToken ct)
        {
            var listas = new Dictionary<string, IReadOnlyList<ValorLista>>(StringComparer.Ordinal);
            var nombres = listasDeColumnas.Where(l => l != null).Select(l => l!).Distinct().ToList();
            if (nombres.Count == 0)
                return listas;
            // Las listas del catálogo (categorías, subcategorías, marcas) y SI o NO y condición frente al IVA son las de «Cambiar datos».
            var catalogo = PlantillaCorreccion.De(EntidadMaestra.Producto);
            var ctx = new ContextoCorreccion();
            if (nombres.Any(n => n is PlantillaProducto.ListaCategorias or PlantillaProducto.ListaSubcategorias or PlantillaProducto.ListaMarcas))
                await catalogo.CargarContextoAsync(_db, ctx, ct);
            foreach (var nombre in nombres)
            {
                if (nombre == AltasPlanilla.ListaTiposDocumento)
                    listas[nombre] = TiposDocumentoIdentidad.Todos.Select(t => new ValorLista(t.Codigo, t.Nombre)).ToList();
                else if (nombre == AltasPlanilla.ListaAlicuotas)
                    listas[nombre] = (await AlicuotasAsync(ct)).Values.OrderBy(a => a.Porcentaje).ThenBy(a => a.Codigo, StringComparer.OrdinalIgnoreCase)
                        .Select(a => new ValorLista(a.Codigo, a.Nombre)).ToList();
                else
                    listas[nombre] = catalogo.ValoresLista(nombre, ctx);
            }
            return listas;
        }

        private async Task<Dictionary<string, AlicuotaIVA>> AlicuotasAsync(CancellationToken ct) =>
            (await _db.AlicuotasIVA.AsNoTracking().Where(a => !a.IsDeleted && a.Activa).ToListAsync(ct))
            .GroupBy(a => a.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla de altas y arma la vista previa sin crear nada (lote <see cref="TipoImportacionLote.Alta"/> en estado
        /// <see cref="EstadoImportacionLote.Simulado"/>). Devuelve el Id del lote o el motivo por el que el archivo no se pudo leer.
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararAltaAsync(
            EntidadMaestra entidad, string? nombreArchivo, Stream contenido, string? usuario, CancellationToken ct = default)
        {
            if (!AltasPlanilla.Entidades.Contains(entidad))
                return (null, "Este maestro no tiene planilla de altas.");
            if (entidad == EntidadMaestra.Producto && await DolarizadoAsync(ct))
                return (null, MensajeAltaProductosDolarizada);

            var bytes = await LeerHastaAsync(contenido, PerfilPlanilla.MaximoBytesDatos, ct);
            if (bytes == null)
                return (null, $"El archivo pasa de {PerfilPlanilla.Datos.MaximoEnTexto}. Dividí la planilla en partes y subilas de a una.");
            var (hoja, errorLectura) = await LectorPlanilla.LeerAsync(bytes, MaximoFilas, ct);
            if (hoja == null)
                return (null, errorLectura);

            var encabezado = hoja.Filas[0].Celdas.Select(c => c.Trim()).ToList();
            var esperado = AltasPlanilla.Encabezados(entidad);
            // La planilla de las filas para corregir trae una columna más al final, que no se lee.
            var conCorregir = encabezado.Count == esperado.Count + 1 && encabezado[^1] == AltasPlanilla.EncabezadoCorregir;
            if (!(conCorregir ? encabezado.Take(esperado.Count) : encabezado).SequenceEqual(esperado, StringComparer.Ordinal))
                return (null, OtraPlanillaAlta(entidad, encabezado)
                    ?? "Las columnas no coinciden con la planilla de altas. Descargá la planilla vacía de nuevo y no agregues, quites ni muevas "
                       + "columnas (guardala como libro de Excel o como CSV separado por punto y coma).");

            var datos = hoja.Filas.Skip(1).ToList();
            if (datos.Count == 0)
                return (null, "La planilla no tiene filas: escribí un registro por fila, desde la fila 2.");
            if (datos.Count > MaximoFilas)
                return (null, $"La planilla tiene {datos.Count:N0} filas; el máximo es {MaximoFilas:N0}. Dividila en partes y subilas de a una.");

            var filas = datos.Select(f => LeerFilaAlta(f, esperado.Count, conCorregir)).ToList();
            try
            {
                var refs = await ReferenciasAltaAsync(entidad, ct);
                InterpretarFilasAlta(entidad, filas, refs, OpcionesAlta.Altas);
                await ProbarAltasAsync(entidad, filas, refs, Usuario(usuario), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo preparar la vista previa de una planilla de altas de {Entidad}", entidad);
                return (null, "No se pudo preparar la vista previa. Probá de nuevo en unos minutos.");
            }

            var items = filas.Select(f => ItemAlta(entidad, f)).ToList();
            var ahora = DateTime.UtcNow;
            var lote = new ImportacionLote
            {
                Tipo = TipoImportacionLote.Alta,
                Estado = EstadoImportacionLote.Simulado,
                Entidad = entidad,
                ArchivoNombre = Recortar(Path.GetFileName(nombreArchivo ?? string.Empty), 260),
                ArchivoHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                Usuario = usuario,
                Inicio = ahora,
                Fin = ahora,
                TotalFilas = items.Count,
                Creados = items.Count(i => i.Accion == AccionImportacionItem.Crear),
                Conflictos = items.Count(i => i.Accion == AccionImportacionItem.Conflicto),
                Errores = items.Count(i => i.Accion == AccionImportacionItem.Error),
                Items = items,
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de planilla de altas {LoteId} ({Entidad}): {Filas} filas, {Crear} para crear, {Conflictos} en conflicto, {Errores} con error",
                lote.Id, entidad, lote.TotalFilas, lote.Creados, lote.Conflictos, lote.Errores);
            return (lote.Id, null);
        }

        /// <summary>Si el encabezado es el de otra planilla de altas o el de «Cambiar datos», dónde se sube.</summary>
        private static string? OtraPlanillaAlta(EntidadMaestra entidad, IReadOnlyList<string> encabezado)
        {
            var sinCorregir = encabezado.Count > 0 && encabezado[^1] == AltasPlanilla.EncabezadoCorregir ? encabezado.Take(encabezado.Count - 1) : encabezado;
            foreach (var otra in AltasPlanilla.Entidades.Where(e => e != entidad))
                if (sinCorregir.SequenceEqual(AltasPlanilla.Encabezados(otra), StringComparer.Ordinal))
                    return $"Esta planilla es de altas de {CalidadDatosUi.Plural(otra).ToLowerInvariant()}: subila desde "
                           + $"{PlanillasUi.DondeSeImporta(otra)}.";
            return PerfilPlanilla.Datos.Entidades.Contains(entidad) && encabezado.SequenceEqual(PerfilPlanilla.Datos.Encabezados(entidad), StringComparer.Ordinal)
                ? "Esta es la planilla «Cambiar datos»: subila en «Cambiar datos con una planilla»."
                : null;
        }

        // ---- Aplicar, descartar y consultar --------------------------------------------------------------------------------

        /// <summary>
        /// Crea lo de la vista previa: todo junto o nada, una sola vez y solo quien la subió. Devuelve el lote aplicado o el motivo por
        /// el que no se creó nada.
        /// </summary>
        public async Task<(ImportacionLote? Lote, string? Error)> AplicarAltaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Alta, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (null, "No se encontró la vista previa.");
            if (lote.Estado != EstadoImportacionLote.Simulado)
                return (null, PrecioService.MensajePlanillaYaUsada);
            var items = await ItemsAsync(loteId, ct);
            var conProblemas = items.Count(i => i.Accion is AccionImportacionItem.Error or AccionImportacionItem.Conflicto);
            if (conProblemas > 0)
                return (null, (conProblemas == 1 ? "Una fila no se puede crear" : $"{conProblemas:N0} filas no se pueden crear")
                              + ". La planilla se crea toda junta o nada: corregilas (podés bajar solo esas filas) y subila de nuevo.");
            if (!items.Any(i => i.Accion == AccionImportacionItem.Crear))
                return (null, "La planilla no trae nada para crear.");
            if (entidad == EntidadMaestra.Producto && await DolarizadoAsync(ct))
                return (null, MensajeAltaProductosDolarizada);

            // Tomado el lote, se termina aunque se cierre la pestaña: una transacción a medias no se deja colgada.
            var sinCorte = CancellationToken.None;
            var columnas = AltasPlanilla.Columnas(entidad).Count;
            var filas = items.Select(i =>
            {
                var guardadas = DetalleAlta(i).Celdas;
                return new FilaAlta
                {
                    Numero = i.Fila ?? 0,
                    ItemId = i.Id,
                    Celdas = Enumerable.Range(0, columnas).Select(c => c < guardadas.Length ? guardadas[c] : string.Empty).ToArray(),
                };
            }).ToList();

            var creada = false;
            string? falla = null;
            await using (var tx = await _db.Database.BeginTransactionAsync(sinCorte))
            {
                try
                {
                    // Una sola vez: un segundo «Aplicar» espera el bloqueo de esta fila y después la encuentra usada.
                    if (await TomarLoteAsync(loteId, EstadoImportacionLote.Simulado, sinCorte) == 0)
                        return (null, PrecioService.MensajePlanillaYaUsada);

                    // Con los datos de ahora: si alguien creó el mismo código mientras tanto, esa fila es un conflicto y no se crea nada.
                    var refs = await ReferenciasAltaAsync(entidad, sinCorte);
                    InterpretarFilasAlta(entidad, filas, refs, OpcionesAlta.Altas);
                    if (filas.All(f => f.Errores.Count == 0))
                        await CrearFilasAltaAsync(entidad, filas, refs, Usuario(usuario), sinCorte);

                    if (filas.All(f => f.Errores.Count == 0 && f.Accion == AccionImportacionItem.Crear))
                    {
                        var porItem = filas.ToDictionary(f => f.ItemId);
                        foreach (var item in await _db.ImportacionLoteItems.Where(i => i.ImportacionLoteId == loteId).ToListAsync(sinCorte))
                        {
                            item.EntidadId = porItem[item.Id].EntidadId;
                            item.Aplicado = true;
                        }
                        var aplicado = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, sinCorte);
                        aplicado.Estado = EstadoImportacionLote.Aplicado;
                        aplicado.Fin = DateTime.UtcNow;
                        aplicado.Creados = filas.Count;
                        aplicado.Conflictos = 0;
                        aplicado.Errores = 0;
                        await _db.SaveChangesAsync(sinCorte);
                        await tx.CommitAsync(sinCorte);
                        creada = true;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "La planilla de altas {LoteId} no se pudo aplicar", loteId);
                    falla = MensajeAltaFallida;
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }
            }

            if (falla != null)
                return (null, falla);
            if (!creada)
            {
                // Revertido lo creado, el lote sigue sin aplicar: cada fila dice qué cambió y «Aplicar» queda frenado hasta subirla de nuevo.
                await GuardarFilasAltaAsync(entidad, loteId, filas, sinCorte);
                var rechazadas = filas.Count(f => f.Errores.Count > 0);
                return (null, $"Desde la vista previa cambió algo: {(rechazadas == 1 ? "una fila ya no se puede crear" : $"{rechazadas:N0} filas ya no se pueden crear")}. "
                              + "No se creó nada: abajo está el motivo de cada una.");
            }

            await _auditoria.RegistrarEventoAsync(PlanillasUi.ModuloDe(entidad), "importar", entidad.ToString(),
                $"Aplicó la planilla de altas {loteId}: {CalidadDatosUi.Cantidad(entidad, filas.Count)} {CalidadDatosUi.Concordar(entidad, filas.Count == 1 ? "creado" : "creados", filas.Count == 1 ? "creada" : "creadas")}.");
            return (await _db.ImportacionLotes.AsNoTracking().FirstAsync(l => l.Id == loteId, sinCorte), null);
        }

        /// <summary>Descarta una vista previa de altas sin crear nada. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarAltaAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            DescartarAsync(TipoImportacionLote.Alta, loteId, usuario, ct);

        /// <summary>La planilla de altas con sus filas, si es de este usuario.</summary>
        public async Task<LoteAltaViewModel?> ObtenerAltaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Alta, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var items = await ItemsAsync(loteId, ct);
            return new LoteAltaViewModel
            {
                Lote = lote,
                Entidad = entidad,
                Filas = items.Select(i =>
                {
                    var d = DetalleAlta(i);
                    return new FilaAltaVista(i.Fila ?? 0, d.Nombre, d.Clave, i.Accion, i.Aplicado, i.EntidadId, d.Errores);
                }).ToList(),
                Deshacer = ResumenDeshacerDe(lote),
            };
        }

        /// <summary>
        /// Las últimas planillas del usuario en ese maestro (las que puede ver): «Subir planilla» y las de antes, «Cambiar datos» y de
        /// altas.
        /// </summary>
        public async Task<IReadOnlyList<ImportacionLote>> UltimasDelMaestroAsync(
            EntidadMaestra entidad, string? usuario, bool cambiarDatos, bool altas, bool subir, int cantidad, CancellationToken ct = default)
        {
            var tipos = new List<TipoImportacionLote>();
            if (subir)
                tipos.Add(PerfilPlanilla.Unica.TipoLote);
            if (cambiarDatos)
                tipos.Add(PerfilPlanilla.Datos.TipoLote);
            if (altas)
                tipos.Add(TipoImportacionLote.Alta);
            if (tipos.Count == 0)
                return [];
            return await _db.ImportacionLotes.AsNoTracking()
                .Where(l => tipos.Contains(l.Tipo) && l.Entidad == entidad && l.Usuario == usuario)
                .OrderByDescending(l => l.Id)
                .Take(cantidad)
                .ToListAsync(ct);
        }

        // ---- Deshacer ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Q-14: da de baja (baja lógica, con el <c>DeleteAsync</c> de cada servicio) lo que creó la planilla, todo junto o nada. Si un
        /// registro ya se usó, no da de baja ninguno: lo usado se da de baja desde su pantalla.
        /// </summary>
        public async Task<(bool Exitoso, string Mensaje)> DeshacerAltaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Alta, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (false, "No se encontró la planilla.");
            if (lote.Estado == EstadoImportacionLote.Deshecho)
                return (false, "Esta planilla ya se deshizo.");
            if (lote.Estado != EstadoImportacionLote.Aplicado)
                return (false, "Esta planilla no se aplicó: no hay nada para deshacer.");

            var filaDe = FilasDeCreados((await ItemsAsync(loteId, ct)).Where(i => i.Aplicado && i.EntidadId != null));
            var (fin, bloqueos) = await DeshacerEnTransaccionAsync(loteId, lote.Tipo,
                c => BloqueosDeCreadosAsync(entidad, filaDe, c),
                [c => DarDeBajaCreadosAsync(entidad, filaDe, c)]);
            switch (fin)
            {
                case FinDeshacer.YaTomada:
                    return (false, MensajeDeshaciendose);
                case FinDeshacer.Fallida:
                    return (false, "No se pudo deshacer la planilla y no se dio de baja nada. Intentá de nuevo en unos minutos.");
                case FinDeshacer.Bloqueada:
                    return (false, $"No se deshizo: {(bloqueos.Count == 1 ? "un registro ya se usó" : $"{bloqueos.Count:N0} registros ya se usaron")} "
                                   + "y la planilla se deshace toda junta o nada. No se dio de baja nada: abajo están cuáles lo impiden "
                                   + "(lo usado se da de baja desde su pantalla).");
            }

            await _auditoria.RegistrarEventoAsync(PlanillasUi.ModuloDe(entidad), "importar", entidad.ToString(),
                $"Deshizo la planilla de altas {loteId}: baja de {CalidadDatosUi.Cantidad(entidad, filaDe.Count)}.");
            return (true, $"Se deshizo la planilla: se dio de baja lo que había creado ({CalidadDatosUi.Cantidad(entidad, filaDe.Count)}).");
        }

        /// <summary>
        /// Q-36: vuelve cada fila aplicada de una planilla «Cambiar datos» a sus valores de antes, con el servicio y las validaciones del
        /// maestro, todo junto o nada. Si una fila cambió después de aplicarla (algún valor de hoy no es el que dejó la planilla), no
        /// vuelve ninguna y lista cuáles lo impiden.
        /// </summary>
        public async Task<(bool Exitoso, string Mensaje)> DeshacerDatosAsync(
            int loteId, string? usuario, PermisosCorreccion permisos, CancellationToken ct = default)
        {
            var perfil = PerfilPlanilla.Datos;
            var lote = await BuscarLoteAsync(perfil, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (false, "No se encontró la planilla.");
            if (!permisos.EditarEntidad)
                return (false, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");
            if (lote.Estado == EstadoImportacionLote.Deshecho)
                return (false, "Esta planilla ya se deshizo.");
            if (lote.Estado != EstadoImportacionLote.Aplicado)
                return (false, "Esta planilla no se aplicó entera: no se puede deshacer.");

            var plantilla = PlantillaCorreccion.De(entidad);
            var porClave = perfil.Campos(entidad).ToDictionary(c => c.Clave);
            var aplicadas = (await ItemsAsync(loteId, ct))
                .Where(i => i.Aplicado && i.Accion == AccionImportacionItem.Modificar && i.EntidadId != null)
                .ToList();
            if (aplicadas.Count == 0)
                return (false, "La planilla no cambió ningún dato: no hay nada para deshacer.");
            var detalles = aplicadas.ToDictionary(i => i.Id, Detalle);
            if (!permisos.CambiarImportes && detalles.Values.Any(d => d.Cambios.Any(c => porClave.TryGetValue(c.Clave, out var campo) && campo.EsImporte)))
                return (false, "Tu rol no permite cambiar costos ni precios (permiso «Aplicar cambio» de Precios).");

            var filas = aplicadas.Select(i => new FilaAVolver(i.Fila ?? 0, i.EntidadId!.Value, detalles[i.Id].Cambios)).ToList();
            var (fin, bloqueos) = await DeshacerEnTransaccionAsync(loteId, lote.Tipo,
                c => BloqueosDeModificacionesAsync(plantilla, porClave, filas, c),
                [c => VolverModificacionesAsync(plantilla, porClave, filas, provisionales: false, c)]);
            switch (fin)
            {
                case FinDeshacer.YaTomada:
                    return (false, MensajeDeshaciendose);
                case FinDeshacer.Fallida:
                    return (false, "No se pudo deshacer la planilla y no se cambió nada. Intentá de nuevo en unos minutos.");
                case FinDeshacer.Bloqueada:
                    return (false, $"No se deshizo: {(bloqueos.Count == 1 ? "una fila no se puede volver atrás" : $"{bloqueos.Count:N0} filas no se pueden volver atrás")} "
                                   + "y la planilla se deshace toda junta o nada. No se cambió nada: abajo están cuáles lo impiden.");
            }

            var (modulo, accion) = perfil.Auditoria(entidad);
            await _auditoria.RegistrarEventoAsync(modulo, accion, entidad.ToString(),
                $"Deshizo la planilla {loteId} («Cambiar datos»): {CalidadDatosUi.Cantidad(entidad, aplicadas.Count)} volvieron a sus datos de antes.");
            return (true, $"Se deshizo la planilla: {CalidadDatosUi.Cantidad(entidad, aplicadas.Count)} "
                          + (aplicadas.Count == 1 ? "volvió" : "volvieron") + " a sus datos de antes.");
        }

        private const string MensajeDeshaciendose = "Esta planilla ya se deshizo o se está deshaciendo.";

        /// <summary>Cómo terminó un deshacer (<see cref="DeshacerEnTransaccionAsync"/>).</summary>
        private enum FinDeshacer
        {
            /// <summary>Se deshizo todo y el lote quedó Deshecho.</summary>
            Deshecha,
            /// <summary>Otro pedido ya lo deshizo o lo está deshaciendo: no se hizo nada.</summary>
            YaTomada,
            /// <summary>Algo lo impide: no se cambió nada y lo que lo impide quedó guardado en el lote.</summary>
            Bloqueada,
            /// <summary>Falló la base u otra cosa inesperada: no se cambió nada.</summary>
            Fallida,
        }

        /// <summary>Una fila aplicada que cambió un registro: su número, el registro y lo que le cambió (con el valor de antes).</summary>
        private sealed record FilaAVolver(int Fila, int EntidadId, IReadOnlyList<CambioCampo> Cambios);

        /// <summary>
        /// Lo común de los tres «Deshacer» (altas, «Cambiar datos» y la planilla única), todo junto o nada, en una transacción: toma el
        /// lote (de Aplicado a En curso, una sola vez), junta todo lo que lo impide (<paramref name="controlar"/>) y, si no hay nada,
        /// corre <paramref name="pasos"/> en orden mientras ninguno encuentre algo que lo impida. Sin bloqueos, deja el lote Deshecho y
        /// confirma: Calidad de datos revalida lo tocado una sola vez, al confirmar (<c>CalidadDatosAlGuardar</c>). Con bloqueos, revierte
        /// todo (el lote sigue Aplicado) y los guarda en el lote (<see cref="GuardarBloqueosAsync"/>, los primeros 200). Empezado, se
        /// termina aunque se cierre la pestaña: una transacción a medias no se deja colgada.
        /// </summary>
        private async Task<(FinDeshacer Fin, IReadOnlyList<BloqueoDeshacer> Bloqueos)> DeshacerEnTransaccionAsync(
            int loteId, TipoImportacionLote tipo, Func<CancellationToken, Task<List<BloqueoDeshacer>>> controlar,
            IReadOnlyList<Func<CancellationToken, Task<List<BloqueoDeshacer>>>> pasos)
        {
            var sinCorte = CancellationToken.None;
            var bloqueos = new List<BloqueoDeshacer>();
            var fin = FinDeshacer.Bloqueada;
            await using (var tx = await _db.Database.BeginTransactionAsync(sinCorte))
            {
                try
                {
                    if (await TomarLoteAsync(loteId, EstadoImportacionLote.Aplicado, sinCorte) == 0)
                        return (FinDeshacer.YaTomada, []);

                    bloqueos.AddRange(await controlar(sinCorte));
                    foreach (var paso in pasos)
                    {
                        if (bloqueos.Count > 0)
                            break;
                        bloqueos.AddRange(await paso(sinCorte));
                    }

                    if (bloqueos.Count == 0)
                    {
                        await CerrarDeshacerAsync(loteId, sinCorte);
                        await tx.CommitAsync(sinCorte);
                        fin = FinDeshacer.Deshecha;
                    }
                    else
                        await tx.RollbackAsync(sinCorte);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "La planilla {LoteId} ({Tipo}) no se pudo deshacer", loteId, tipo);
                    fin = FinDeshacer.Fallida;
                    // Lo guardado antes de la falla se revierte con la transacción: Calidad de datos no lo revalida.
                    _db.DescartarCalidadTrasConfirmar();
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }
            }

            if (fin == FinDeshacer.Bloqueada)
                await GuardarBloqueosAsync(loteId, bloqueos, sinCorte);
            return (fin, bloqueos);
        }

        /// <summary>Lo que creó la planilla: el Id de cada registro creado → su número de fila.</summary>
        private static Dictionary<int, int> FilasDeCreados(IEnumerable<ImportacionLoteItem> creados) =>
            creados.GroupBy(i => i.EntidadId!.Value).ToDictionary(g => g.Key, g => g.First().Fila ?? 0);

        /// <summary>Q-14: lo creado que ya se usó (<see cref="UsosAsync"/>), una fila por registro.</summary>
        private async Task<List<BloqueoDeshacer>> BloqueosDeCreadosAsync(EntidadMaestra entidad, Dictionary<int, int> filaDe, CancellationToken ct)
        {
            var bloqueos = new List<BloqueoDeshacer>();
            foreach (var tanda in filaDe.Keys.Chunk(LoteCarga))
                foreach (var (id, motivo) in await UsosAsync(entidad, tanda, filaDe.Keys, ct))
                    bloqueos.Add(new BloqueoDeshacer(filaDe[id], motivo));
            return bloqueos;
        }

        /// <summary>
        /// Da de baja lo creado con el servicio del maestro, las subcategorías antes que sus principales (<see cref="OrdenDeBajaAsync"/>).
        /// Lo que el servicio no deja dar de baja es un bloqueo (se siguen probando los demás, para listarlos todos). Dado de baja todo,
        /// vuelve a buscar los usos (<see cref="BloqueosDeCreadosAsync"/>): lo que se usó entre el primer control y la baja (un producto
        /// nuevo en la categoría creada, una venta al cliente creado) también lo impide. Desde la baja, ese registro queda tomado por esta
        /// transacción: lo que se guarde después espera a que termine y lo tiene que rechazar su propio servicio, como con la baja por
        /// pantalla.
        /// </summary>
        private async Task<List<BloqueoDeshacer>> DarDeBajaCreadosAsync(EntidadMaestra entidad, Dictionary<int, int> filaDe, CancellationToken ct)
        {
            var bloqueos = new List<BloqueoDeshacer>();
            foreach (var id in await OrdenDeBajaAsync(entidad, filaDe.Keys.ToList(), ct))
            {
                try
                {
                    await DarDeBajaAsync(entidad, id);
                }
                catch (InvalidOperationException ex) when (!ImportadorMaestrosService.EsFallaDeBase(ex))
                {
                    bloqueos.Add(new BloqueoDeshacer(filaDe[id], Recortar(ex.Message, 300)));
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }
            }
            if (bloqueos.Count == 0)
                bloqueos.AddRange(await BloqueosDeCreadosAsync(entidad, filaDe, ct));
            return bloqueos;
        }

        /// <summary>Q-36: las filas cuyo registro ya no existe o cambió después de aplicar la planilla (<see cref="CambiadoDespues"/>).</summary>
        private async Task<List<BloqueoDeshacer>> BloqueosDeModificacionesAsync(
            PlantillaCorreccion plantilla, IReadOnlyDictionary<string, CampoCorreccion> porClave, IReadOnlyList<FilaAVolver> filas,
            CancellationToken ct)
        {
            var bloqueos = new List<BloqueoDeshacer>();
            if (filas.Count == 0)
                return bloqueos;
            var actuales = await CargarAsync(plantilla, filas.Select(f => f.EntidadId).Distinct().ToList(), ct);
            foreach (var fila in filas)
            {
                if (!actuales.TryGetValue(fila.EntidadId, out var actual))
                    bloqueos.Add(new BloqueoDeshacer(fila.Fila, "El registro ya no existe o fue dado de baja."));
                else if (CambiadoDespues(plantilla, porClave, actual, fila.Cambios) is { } motivo)
                    bloqueos.Add(new BloqueoDeshacer(fila.Fila, motivo));
            }
            return bloqueos;
        }

        /// <summary>Vuelve cada fila a sus valores de antes (<see cref="VolverFilaAsync"/>); la que no se puede es un bloqueo.</summary>
        private async Task<List<BloqueoDeshacer>> VolverModificacionesAsync(
            PlantillaCorreccion plantilla, IReadOnlyDictionary<string, CampoCorreccion> porClave, IReadOnlyList<FilaAVolver> filas,
            bool provisionales, CancellationToken ct)
        {
            var bloqueos = new List<BloqueoDeshacer>();
            if (filas.Count == 0)
                return bloqueos;
            var ctx = new ContextoCorreccion();
            await plantilla.CargarContextoAsync(_db, ctx, ct);
            foreach (var fila in filas)
                if (await VolverFilaAsync(plantilla, porClave, ctx, fila.EntidadId, fila.Cambios, provisionales, ct) is { } motivo)
                    bloqueos.Add(new BloqueoDeshacer(fila.Fila, motivo));
            return bloqueos;
        }

        /// <summary>El último intento de deshacer la planilla, si hubo (lo guarda <see cref="ImportacionLote.Resumen"/>).</summary>
        public static ResumenDeshacer? ResumenDeshacerDe(ImportacionLote lote)
        {
            if (lote.Tipo is not (TipoImportacionLote.Alta or TipoImportacionLote.Modificacion or TipoImportacionLote.StockInicial
                    or TipoImportacionLote.Planilla)
                || string.IsNullOrWhiteSpace(lote.Resumen))
                return null;
            try
            {
                return JsonSerializer.Deserialize<ResumenDeshacer>(lote.Resumen, Json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Vuelve una fila a sus valores de antes. Devuelve el motivo por el que no se pudo (null si volvió).</summary>
        /// <param name="provisionales">
        /// Q-43 (planilla única): un valor provisional de antes (CUIT 00000000000, «SIN DOMICILIO», área 000, condición pendiente) vuelve
        /// tal cual. Lo tenía el registro antes de la planilla; la lectura de la planilla lo rechaza solo cuando pisa un dato real, y
        /// Calidad de datos lo vuelve a marcar al confirmar. En «Cambiar datos» (false) pasa por las validaciones como cualquier otro.
        /// </param>
        private async Task<string?> VolverFilaAsync(
            PlantillaCorreccion plantilla, IReadOnlyDictionary<string, CampoCorreccion> porClave, ContextoCorreccion ctx, int id,
            IReadOnlyList<CambioCampo> cambios, bool provisionales, CancellationToken ct)
        {
            _db.ChangeTracker.Clear();
            if (!(await plantilla.CargarAsync(_db, [id], ct)).TryGetValue(id, out var actual))
                return "El registro ya no existe o fue dado de baja.";
            // Se compara otra vez sobre lo recién leído: otra persona pudo cambiar la fila mientras se volvían las anteriores.
            // Desde acá hasta guardar lo cubre la versión del registro (DbUpdateConcurrencyException).
            if (CambiadoDespues(plantilla, porClave, actual, cambios) is { } cambiado)
                return cambiado;

            // El cambio al revés: lo de antes vuelve a pasar por las validaciones de hoy (un valor vacío se vacía).
            var reversa = cambios.Select(c => new CambioCampo(c.Clave, c.Encabezado, c.Despues, c.Antes)).ToList();
            var errores = new List<string>();
            ctx.CambiosFila = reversa;
            foreach (var cambio in reversa.Where(c => c.Despues.Length > 0))
            {
                if (provisionales && EsProvisional(plantilla.Entidad, cambio.Clave, cambio.Despues))
                    continue;
                if (plantilla.Interpretar(porClave[cambio.Clave], cambio.Despues, actual, ctx).Error != null)
                    errores.Add($"{cambio.Encabezado}: el valor de antes ya no pasa las validaciones de hoy.");
            }
            if (errores.Count == 0)
                errores.AddRange(plantilla.RevisarFila(actual, reversa, ctx));
            ctx.CambiosFila = [];
            if (errores.Count > 0)
                return Recortar(string.Join(" ", errores), 300);

            try
            {
                plantilla.Asignar(actual.Entidad, reversa, ctx);
                VaciarCampos(actual.Entidad, reversa);
                await plantilla.GuardarAsync(_servicios, actual.Entidad);
                return null;
            }
            catch (DbUpdateConcurrencyException)
            {
                return "Se modificó mientras se deshacía la planilla.";
            }
            catch (InvalidOperationException ex) when (!ImportadorMaestrosService.EsFallaDeBase(ex))
            {
                return Recortar(ex.Message, 300);
            }
        }

        /// <summary>Las columnas de la fila que ya no tienen el valor que dejó la planilla, o null si están todas igual.</summary>
        private static string? CambiadoDespues(
            PlantillaCorreccion plantilla, IReadOnlyDictionary<string, CampoCorreccion> porClave, RegistroCorregible actual,
            IReadOnlyList<CambioCampo> cambios)
        {
            var cambiadas = cambios
                .Where(c => !porClave.TryGetValue(c.Clave, out var campo) || !actual.Valores.TryGetValue(c.Clave, out var hoy)
                            || !plantilla.Igual(campo, hoy, c.Despues))
                .Select(c => c.Encabezado)
                .ToList();
            return cambiadas.Count > 0 ? $"Se cambió después de aplicar la planilla: {string.Join(", ", cambiadas)}." : null;
        }

        /// <summary>
        /// Lo que estaba vacío antes vuelve a quedar vacío: <see cref="PlantillaCorreccion.Asignar"/> no vacía las fechas ni las
        /// referencias (una celda vacía no cambia nada en una planilla), así que se vacían acá. Una referencia se vacía en su clave
        /// foránea («Subcategoria» → SubcategoriaId); un texto obligatorio (Teléfono o Domicilio del cliente) vuelve a «», no a null.
        /// </summary>
        private static void VaciarCampos(object entidad, IReadOnlyList<CambioCampo> reversa)
        {
            var tipo = entidad.GetType();
            var anulabilidad = new NullabilityInfoContext();
            foreach (var cambio in reversa.Where(c => c.Despues.Length == 0))
            {
                var propiedad = tipo.GetProperty(cambio.Clave);
                if (propiedad is null || !(propiedad.PropertyType == typeof(string) || propiedad.PropertyType.IsValueType))
                    propiedad = tipo.GetProperty(cambio.Clave + "Id");
                if (propiedad is not { CanWrite: true })
                    continue;
                if (Nullable.GetUnderlyingType(propiedad.PropertyType) != null)
                    propiedad.SetValue(entidad, null);
                else if (propiedad.PropertyType == typeof(string))
                    propiedad.SetValue(entidad, anulabilidad.Create(propiedad).WriteState == NullabilityState.Nullable ? null : string.Empty);
            }
        }

        // ---- Auxiliares -------------------------------------------------------------------------------------------------------

        /// <summary>Una fila que crea un registro (internal: la leen las pruebas de la planilla única).</summary>
        internal sealed class FilaAlta
        {
            public required int Numero { get; init; }
            public required string[] Celdas { get; init; }
            public int ItemId { get; init; }
            public string Nombre { get; set; } = string.Empty;
            public string? Clave { get; set; }
            /// <summary>La clave para encontrar filas repetidas (código, CUIT o tipo y número de documento, normalizados).</summary>
            public string? ClaveUnica { get; set; }
            /// <summary>En Categorías: el código de la categoría padre (null en una principal).</summary>
            public string? Padre { get; set; }
            public object? Formulario { get; set; }
            public AccionImportacionItem? Accion { get; set; }
            public int? EntidadId { get; set; }
            /// <summary>Errores de lectura: no se vuelven a leer al aplicar.</summary>
            public List<ErrorAlta> ErroresDeLectura { get; } = new();
            public List<ErrorAlta> Errores { get; } = new();
            /// <summary>Lo que la fila tiene que saber y no la frena (planilla única: un obligatorio completado con su provisional).</summary>
            public List<ErrorAlta> Avisos { get; } = new();
            /// <summary>Propiedades del formulario que no se validan (planilla única: el precio de un producto inactivo).</summary>
            public string[] IgnorarEnFormulario { get; set; } = [];
        }

        /// <summary>Datos de referencia de una planilla de altas (se leen una vez por archivo).</summary>
        internal sealed class ReferenciasAlta
        {
            public ContextoCorreccion Catalogo { get; } = new();
            public Dictionary<string, AlicuotaIVA> Alicuotas { get; set; } = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Categorías principales creadas por esta planilla (código → Id), para sus subcategorías.</summary>
            public Dictionary<string, int> Creadas { get; } = new(StringComparer.OrdinalIgnoreCase);
        }

        internal async Task<ReferenciasAlta> ReferenciasAltaAsync(EntidadMaestra entidad, CancellationToken ct)
        {
            var refs = new ReferenciasAlta();
            if (entidad is EntidadMaestra.Producto or EntidadMaestra.Categoria)
                await PlantillaCorreccion.De(EntidadMaestra.Producto).CargarContextoAsync(_db, refs.Catalogo, ct);
            if (entidad == EntidadMaestra.Producto)
                refs.Alicuotas = await AlicuotasAsync(ct);
            return refs;
        }

        private static FilaAlta LeerFilaAlta(FilaPlanilla renglon, int columnas, bool conCorregir)
        {
            var celdas = renglon.Celdas;
            var fila = new FilaAlta
            {
                Numero = renglon.Numero,
                Celdas = Enumerable.Range(0, columnas)
                    .Select(c => c < celdas.Length ? Recortar(celdas[c].Trim(), MaximoLargoCelda) : string.Empty)
                    .ToArray(),
            };
            if (celdas.Length > columnas + (conCorregir ? 1 : 0))
                fila.ErroresDeLectura.Add(new ErrorAlta(null, "La fila tiene más columnas que el encabezado."));
            if (celdas.Take(columnas).Any(c => c.Length > MaximoLargoCelda))
                fila.ErroresDeLectura.Add(new ErrorAlta(null, $"La fila tiene una celda de más de {MaximoLargoCelda:N0} caracteres."));
            return fila;
        }

        /// <summary>
        /// Lee cada fila con el formulario del maestro: obligatorias, formatos, referencias por código, los atributos del ViewModel y
        /// las filas repetidas. Deja en cada fila su formulario o sus errores (columna y motivo) y, con las opciones de la planilla
        /// única, sus avisos. Las celdas se ubican por la clave de su columna (<see cref="OpcionesAlta.Columnas"/>): una columna que
        /// la fila no tiene se lee vacía.
        /// </summary>
        internal static void InterpretarFilasAlta(EntidadMaestra entidad, IReadOnlyList<FilaAlta> filas, ReferenciasAlta refs, OpcionesAlta opciones)
        {
            var columnas = AltasPlanilla.Columnas(entidad);
            var disposicion = opciones.Columnas ?? columnas.Select(c => (c.Clave, c.Encabezado)).ToList();
            var indice = disposicion.Select((c, i) => (c.Clave, i)).ToDictionary(p => p.Clave, p => p.i, StringComparer.Ordinal);
            var encabezado = disposicion.ToDictionary(c => c.Clave, c => c.Encabezado, StringComparer.Ordinal);
            string CeldaDe(FilaAlta fila, string clave) =>
                indice.TryGetValue(clave, out var i) && i < fila.Celdas.Length ? fila.Celdas[i] : string.Empty;
            // Las principales que trae la planilla (para las subcategorías que las nombran).
            var principalesDelArchivo = entidad == EntidadMaestra.Categoria
                ? filas.Where(f => CeldaDe(f, "Padre").Length == 0).Select(f => CeldaDe(f, "Codigo"))
                    .Where(c => c.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : [];

            foreach (var fila in filas)
            {
                fila.Errores.Clear();
                fila.Errores.AddRange(fila.ErroresDeLectura);
                fila.Avisos.Clear();
                fila.IgnorarEnFormulario = [];
                fila.Formulario = null;
                fila.Accion = null;
                fila.EntidadId = null;
                if (fila.Errores.Count > 0)
                    continue;

                string Celda(string clave) => CeldaDe(fila, clave);
                string? Opcional(string clave) => Celda(clave) is { Length: > 0 } valor ? valor : null;
                void Error(string clave, string mensaje) => fila.Errores.Add(new ErrorAlta(encabezado.GetValueOrDefault(clave), mensaje));
                void Aviso(string clave, string mensaje) => fila.Avisos.Add(new ErrorAlta(encabezado.GetValueOrDefault(clave), mensaje));

                // Q-43: con qué estado se crea. Sin la columna o vacía, activo (como en el formulario).
                var activo = true;
                if (opciones.LeerEstado && Opcional(PlantillaCorreccion.ClaveEstado) is { } estado)
                {
                    if (PlantillaCorreccion.LeerEstado(estado) is { } leido)
                        activo = leido;
                    else
                        Error(PlantillaCorreccion.ClaveEstado, PlantillaCorreccion.MensajeEstadoInvalido);
                }

                foreach (var columna in columnas.Where(c => c.Obligatoria && Celda(c.Clave).Length == 0))
                {
                    // Q-43: vacía, se completa con su valor provisional (abajo, con un aviso en la fila).
                    if (opciones.PermitirProvisionales && AltasPlanilla.SeCompletaConProvisional(entidad, columna.Clave))
                        continue;
                    // Q-43: un producto inactivo se crea sin precio de venta, como en la importación inicial (DEC-04).
                    if (opciones.LeerEstado && (entidad, columna.Clave) == (EntidadMaestra.Producto, "PrecioVenta"))
                    {
                        if (activo)
                            Error(columna.Clave, "Es obligatoria en un producto activo. Para crearlo sin precio, escribí «Inactivo» en «Estado».");
                        continue;
                    }
                    Error(columna.Clave, "Es obligatoria.");
                }

                object formulario;
                switch (entidad)
                {
                    case EntidadMaestra.Categoria:
                        formulario = new CategoriaViewModel
                        {
                            Codigo = Celda("Codigo"), Nombre = Celda("Nombre"), Descripcion = Opcional("Descripcion"), Activo = activo,
                        };
                        fila.Padre = Opcional("Padre");
                        if (fila.Padre is { } padre)
                        {
                            if (refs.Catalogo.SubcategoriaPorCodigo.ContainsKey(padre))
                                Error("Padre", $"«{padre}» es una subcategoría: la categoría padre tiene que ser una categoría principal.");
                            else if (string.Equals(padre, Celda("Codigo"), StringComparison.OrdinalIgnoreCase))
                                Error("Padre", "Una categoría no puede ser su propia categoría padre.");
                            else if (!refs.Catalogo.CategoriaPorCodigo.ContainsKey(padre) && !principalesDelArchivo.Contains(padre))
                                Error("Padre", $"No hay una categoría principal con el código «{padre}», ni en el ERP ni en esta planilla.");
                        }
                        fila.Clave = Celda("Codigo");
                        fila.ClaveUnica = fila.Clave.ToUpperInvariant();
                        fila.Nombre = Recortar(Celda("Nombre").Length > 0 ? Celda("Nombre") : Celda("Codigo"), 200);
                        break;

                    case EntidadMaestra.Marca:
                        formulario = new MarcaViewModel
                        {
                            Codigo = Celda("Codigo"), Nombre = Celda("Nombre"), Descripcion = Opcional("Descripcion"),
                            PaisOrigen = Opcional("PaisOrigen"), Activo = activo,
                        };
                        fila.Clave = Celda("Codigo");
                        fila.ClaveUnica = fila.Clave.ToUpperInvariant();
                        fila.Nombre = Recortar(Celda("Nombre").Length > 0 ? Celda("Nombre") : Celda("Codigo"), 200);
                        break;

                    case EntidadMaestra.Proveedor:
                        var cuit = PlantillaCorreccion.Digitos(Celda("Cuit"));
                        if (Celda("Cuit").Length == 0 && opciones.PermitirProvisionales)
                        {
                            // Q-43: sin CUIT, el provisional (no identifica a ninguno: siempre crea). Calidad de datos lo marca.
                            cuit = ValoresProvisionales.CuitProveedor;
                            Aviso("Cuit", $"Vacía: se completó con el CUIT provisional ({ValoresProvisionales.CuitProveedor}). "
                                          + "Calidad de datos lo marca para cargar el real.");
                        }
                        else if (Celda("Cuit").Length > 0)
                        {
                            // Q-15 (N-38): en «Dar de alta», el CUIT tiene que ser real. La planilla única (Q-43) acepta el provisional.
                            if (Celda("Cuit").Any(c => !char.IsDigit(c) && c is not ('-' or ' ' or '.')))
                                Error("Cuit", "Escribí solo los 11 números del CUIT (con o sin guiones).");
                            else if (cuit.Length != 11)
                                Error("Cuit", "El CUIT tiene 11 números.");
                            else if (ValoresProvisionales.EsCuitProvisional(cuit))
                            {
                                if (!opciones.PermitirProvisionales)
                                    Error("Cuit", "Es el CUIT provisional: en la planilla el CUIT tiene que ser real. Este proveedor se da de alta desde su pantalla.");
                            }
                            else if (!CuilCuitArgentinoAttribute.EsValido(cuit))
                                Error("Cuit", "No es un CUIT válido: revisá los números y el dígito verificador.");
                        }
                        if (!opciones.PermitirProvisionales && ValoresProvisionales.TieneAreaProvisional(Opcional("Telefono")))
                            Error("Telefono", "El código de área 000 es provisional: escribí el teléfono real.");
                        formulario = new ProveedorViewModel
                        {
                            Cuit = cuit, RazonSocial = Celda("RazonSocial"), NombreFantasia = Opcional("NombreFantasia"),
                            Email = Opcional("Email"), Telefono = Opcional("Telefono"), Direccion = Opcional("Direccion"),
                            Ciudad = Opcional("Ciudad"), Provincia = Opcional("Provincia"), CodigoPostal = Opcional("CodigoPostal"),
                            Contacto = Opcional("Contacto"), Aclaraciones = Opcional("Aclaraciones"), Activo = activo,
                        };
                        fila.Clave = cuit.Length == 11 ? ValoresProvisionales.CuitParaMostrar(cuit) : Celda("Cuit");
                        // El CUIT provisional no es una clave: en la planilla única, dos filas con él son dos proveedores.
                        fila.ClaveUnica = cuit.Length > 0 && !(opciones.PermitirProvisionales && ValoresProvisionales.EsCuitProvisional(cuit))
                            ? cuit
                            : null;
                        fila.Nombre = Recortar(Celda("RazonSocial"), 200);
                        break;

                    case EntidadMaestra.Producto:
                        formulario = InterpretarProducto(fila, refs, Celda, Opcional, Error, opciones, activo);
                        fila.Clave = Celda("Codigo");
                        fila.ClaveUnica = fila.Clave.ToUpperInvariant();
                        fila.Nombre = Recortar(Celda("Nombre").Length > 0 ? Celda("Nombre") : Celda("Codigo"), 200);
                        break;

                    default:
                        formulario = InterpretarCliente(fila, Celda, Opcional, Error, Aviso, opciones, activo);
                        break;
                }

                // Los atributos del formulario del maestro, en la columna que corresponde (si la columna ya tiene su error, no se repite).
                foreach (var error in AltaMaestros.ErroresDelFormulario(formulario, fila.IgnorarEnFormulario))
                {
                    var columna = error.MemberNames.Select(m => encabezado.GetValueOrDefault(AltasPlanilla.ClaveDe(entidad, m))).FirstOrDefault(c => c != null);
                    if (columna == null || fila.Errores.All(e => e.Columna != columna))
                        fila.Errores.Add(new ErrorAlta(columna, error.ErrorMessage ?? "No es válido."));
                }
                fila.Formulario = formulario;
                if (fila.Errores.Count > 0)
                    fila.Accion = AccionImportacionItem.Error;
            }

            // Cada registro una sola vez: dos filas con el mismo código, CUIT o documento no se crean (no se sabe cuál vale).
            var columnaClave = ColumnaClave(entidad);
            foreach (var grupo in filas.Where(f => f.ClaveUnica != null).GroupBy(f => f.ClaveUnica!, StringComparer.Ordinal).Where(g => g.Count() > 1))
            {
                var numeros = string.Join(", ", grupo.Select(f => f.Numero));
                foreach (var f in grupo)
                {
                    f.Errores.Add(new ErrorAlta(columnaClave, $"Está más de una vez en la planilla (filas {numeros}): cada registro va una sola vez."));
                    f.Accion = AccionImportacionItem.Error;
                }
            }
        }

        private static ProductoViewModel InterpretarProducto(
            FilaAlta fila, ReferenciasAlta refs, Func<string, string> celda, Func<string, string?> opcional, Action<string, string> error,
            OpcionesAlta opciones, bool activo)
        {
            var vm = new ProductoViewModel
            {
                Codigo = celda("Codigo"), Nombre = celda("Nombre"), Descripcion = opcional("Descripcion"), Activo = activo,
                // D4: el alta por planilla no carga stock.
                StockActual = 0m,
            };
            var catalogo = refs.Catalogo;
            if (opcional("Categoria") is { } codigoCategoria)
            {
                if (catalogo.CategoriaPorCodigo.TryGetValue(codigoCategoria, out var categoria))
                {
                    if (categoria.Activo)
                        vm.CategoriaId = categoria.Id;
                    else
                        error("Categoria", $"La categoría «{codigoCategoria}» está inactiva.");
                }
                else if (catalogo.SubcategoriaPorCodigo.ContainsKey(codigoCategoria))
                    error("Categoria", $"«{codigoCategoria}» es una subcategoría: escribila en «Subcategoría (código)» y acá su categoría principal.");
                else
                    error("Categoria", $"No hay una categoría con el código «{codigoCategoria}».");
            }
            if (opcional("Subcategoria") is { } codigoSub)
            {
                if (!catalogo.SubcategoriaPorCodigo.TryGetValue(codigoSub, out var sub))
                    error("Subcategoria", $"No hay una subcategoría con el código «{codigoSub}».");
                else if (vm.CategoriaId != 0 && sub.PadreId != vm.CategoriaId)
                    error("Subcategoria", $"La subcategoría «{codigoSub}» no es de la categoría «{celda("Categoria")}».");
                else
                    vm.SubcategoriaId = sub.Id;
            }
            if (opcional("Marca") is { } codigoMarca)
            {
                if (!catalogo.MarcaPorCodigo.TryGetValue(codigoMarca, out var marca))
                    error("Marca", $"No hay una marca con el código «{codigoMarca}».");
                else if (!marca.Activo)
                    error("Marca", $"La marca «{codigoMarca}» está inactiva.");
                else
                    vm.MarcaId = marca.Id;
            }
            if (opcional("Alicuota") is { } codigoAlicuota)
            {
                if (refs.Alicuotas.TryGetValue(codigoAlicuota, out var alicuota))
                {
                    vm.AlicuotaIVAId = alicuota.Id;
                    vm.PorcentajeIVA = alicuota.Porcentaje;
                }
                else
                    error("Alicuota", $"No hay una alícuota de IVA activa con el código «{codigoAlicuota}».");
            }
            if (Importe(opcional("CostoConIva"), out var costo) is { } errorCosto)
                error("CostoConIva", errorCosto);
            vm.PrecioCompra = costo ?? 0m;
            if (Importe(opcional("PrecioVenta"), out var precio) is { } errorPrecio)
                error("PrecioVenta", errorPrecio);
            vm.PrecioVenta = precio ?? 0m;
            // Q-43: un producto inactivo se crea sin precio (vacío o 0), como en la importación inicial (DEC-04). Activo, lo exige el formulario.
            if (opciones.LeerEstado && !activo && vm.PrecioVenta == 0m)
                fila.IgnorarEnFormulario = [nameof(ProductoViewModel.PrecioVenta)];
            if (opcional("StockMinimo") is { } stockMinimo)
            {
                if (PlantillaCorreccion.LeerImporte(stockMinimo, out var minimo) is { } errorMinimo)
                    error("StockMinimo", errorMinimo.Replace("importe", "número", StringComparison.Ordinal));
                else
                    vm.StockMinimo = minimo;
            }
            // La comisión y el código de barras (planilla única; «Dar de alta» no tiene esas columnas y se leen vacías).
            if (opcional("ComisionPorcentaje") is { } comision)
            {
                if (PlantillaCorreccion.LeerImporte(comision, out var porcentaje) is { } errorComision)
                    error("ComisionPorcentaje", errorComision.Replace("importe", "número", StringComparison.Ordinal));
                else
                    vm.ComisionPorcentaje = porcentaje;
            }
            if (opcional("CodigoBarras") is { } codigosBarras)
            {
                var (codigos, errorCodigo) = PlantillaProducto.LeerCodigosBarras(codigosBarras);
                if (PlantillaCorreccion.EsNotacionCientifica(codigosBarras))
                    error("CodigoBarras", $"La planilla lo trae en notación científica («{codigosBarras}»): escribí el código completo.");
                else if (errorCodigo != null)
                    error("CodigoBarras", errorCodigo);
                else
                    vm.Caracteristicas = codigos
                        .Select(c => new ProductoCaracteristicaViewModel { Nombre = CodigoBarras.NombreCaracteristica, Valor = c })
                        .ToList();
            }
            if (opcional("RequiereNumeroSerie") is { } serie)
            {
                if (PlantillaCorreccion.LeerSiNo(serie) is { } requiere)
                    vm.RequiereNumeroSerie = requiere;
                else
                    error("RequiereNumeroSerie", "Escribí SI o NO.");
            }
            return vm;

            // Importe con las reglas del formulario y, como la planilla de precios, sin redondear (Q-11.1).
            static string? Importe(string? texto, out decimal? valor)
            {
                valor = null;
                if (texto == null)
                    return null;
                if (PlantillaCorreccion.EsNotacionCientifica(texto))
                    return $"La planilla lo trae en notación científica («{texto}»): escribí el importe completo.";
                if (PlantillaCorreccion.LeerImporte(texto, out var leido) is { } noEsImporte)
                    return noEsImporte;
                if (decimal.Round(leido, 2) != leido)
                    return "Tiene más de 2 decimales: escribilo con 2 como máximo (no se redondea).";
                valor = leido;
                return null;
            }
        }

        private static string? SinSeparadores(string? numero) =>
            numero == null ? null : TelefonoCliente.QuitarSeparadores(numero) is { Length: > 0 } limpio ? limpio : null;

        private static ClienteViewModel InterpretarCliente(
            FilaAlta fila, Func<string, string> celda, Func<string, string?> opcional, Action<string, string> error,
            Action<string, string> aviso, OpcionesAlta opciones, bool activo)
        {
            var tipo = TiposDocumentoIdentidad.Buscar(opcional("TipoDocumento"));
            if (opcional("TipoDocumento") is { } tipoEscrito && tipo == null)
                error("TipoDocumento", $"«{tipoEscrito}» no es un tipo de documento de la lista.");
            var vm = new ClienteViewModel
            {
                TipoDocumento = tipo?.Codigo ?? TiposDocumentoIdentidad.Dni,
                NumeroDocumento = celda("NumeroDocumento"),
                Apellido = celda("Apellido"),
                Nombre = celda("Nombre"),
                Domicilio = opcional("Domicilio"),
                Localidad = opcional("Localidad"),
                Provincia = opcional("Provincia"),
                CodigoPostal = opcional("CodigoPostal"),
                // El código de área va en su columna (solo la planilla única la tiene) y se guarda tal cual; al número se le quitan
                // los espacios y los guiones, nada más.
                CodigoArea = SinSeparadores(opcional("CodigoArea")),
                Telefono = SinSeparadores(opcional("Telefono")),
                CodigoAreaAlternativo = SinSeparadores(opcional("CodigoAreaAlternativo")),
                TelefonoAlternativo = SinSeparadores(opcional("TelefonoAlternativo")),
                Email = opcional("Email"),
                Observaciones = opcional("Observaciones"),
                // Planilla única; «Dar de alta» no tiene esas columnas y se leen vacías.
                Empleador = opcional("Empleador"),
                TelefonoLaboral = opcional("TelefonoLaboral"),
                Activo = activo,
            };
            if (opciones.PermitirProvisionales)
            {
                // Q-43: se aceptan el domicilio y el código de área provisionales; el domicilio vacío se completa con el provisional.
                if (vm.Domicilio == null)
                {
                    vm.Domicilio = ValoresProvisionales.DomicilioCliente;
                    aviso("Domicilio", $"Vacía: se completó con «{ValoresProvisionales.DomicilioCliente}». Calidad de datos lo marca para cargar el real.");
                }
            }
            else
            {
                if (ValoresProvisionales.EsDomicilioProvisional(vm.Domicilio))
                    error("Domicilio", $"«{ValoresProvisionales.DomicilioCliente}» es provisional: escribí el domicilio real.");
                if (ValoresProvisionales.TieneAreaProvisional(vm.Telefono))
                    error("Telefono", "El código de área 000 es provisional: escribí el teléfono real.");
                if (ValoresProvisionales.TieneAreaProvisional(vm.TelefonoAlternativo))
                    error("TelefonoAlternativo", "El código de área 000 es provisional: escribí el teléfono real.");
                if (ValoresProvisionales.TieneAreaProvisional(vm.TelefonoLaboral))
                    error("TelefonoLaboral", "El código de área 000 es provisional: escribí el teléfono real.");
            }
            var pendiente = CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar);
            if (opcional("CondicionIva") is { } condicionEscrita)
            {
                if (CondicionesIva.DesdeTexto(condicionEscrita) is { } condicion && CondicionesIva.Elegibles.Contains(condicion))
                    vm.CondicionIva = condicion;
                else if (opciones.PermitirProvisionales && string.Equals(condicionEscrita.Trim(), pendiente, StringComparison.OrdinalIgnoreCase))
                    vm.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
                else
                    error("CondicionIva", "Escribí una de estas condiciones: " + string.Join(", ", CondicionesIva.Elegibles.Select(CondicionesIva.Texto)) + "."
                                          + (opciones.PermitirProvisionales ? $" Si no la sabés, dejala vacía: queda «{pendiente}»." : string.Empty));
            }
            else if (opciones.PermitirProvisionales)
            {
                // Q-43: sin condición, queda pendiente de determinar (nunca consumidor final por omisión). Calidad de datos la marca.
                vm.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
                aviso("CondicionIva", $"Vacía: queda «{pendiente}». Calidad de datos la marca para completarla.");
            }
            if (opcional("FechaNacimiento") is { } fecha)
            {
                if (PlantillaCorreccion.LeerFecha(fecha) is { } nacimiento)
                    vm.FechaNacimiento = nacimiento;
                else
                    error("FechaNacimiento", $"«{fecha}» no es una fecha: escribila como día/mes/año (por ejemplo 25/05/1965).");
            }
            if (opcional("CuilCuit") is { } cuilEscrito && tipo != null)
            {
                var cuil = PlantillaCorreccion.Digitos(cuilEscrito);
                var numero = TiposDocumentoIdentidad.NormalizarNumero(tipo.Codigo, vm.NumeroDocumento);
                switch (TiposDocumentoIdentidad.ModoCuil(tipo.Codigo))
                {
                    case ModoCuilDocumento.Numero:
                        if (cuil != numero)
                            error("CuilCuit", $"Con {tipo.Abreviatura} como documento, el CUIL/CUIT es el mismo número: dejala vacía.");
                        break;
                    case ModoCuilDocumento.Partes:
                        if (cuil.Length != 11)
                            error("CuilCuit", "El CUIL/CUIT tiene 11 números.");
                        else if (numero.Length is > 0 and <= 8 && cuil.Substring(2, 8) != numero.PadLeft(8, '0'))
                            error("CuilCuit", "No corresponde al número de documento.");
                        else
                            vm.CuilCuit = cuil;
                        break;
                    default:
                        vm.CuilCuit = cuil;
                        break;
                }
            }

            fila.Clave = $"{tipo?.Abreviatura ?? celda("TipoDocumento")} {celda("NumeroDocumento")}".Trim();
            fila.ClaveUnica = tipo != null && vm.NumeroDocumento.Length > 0
                ? $"{tipo.Codigo}|{TiposDocumentoIdentidad.NormalizarNumero(tipo.Codigo, vm.NumeroDocumento)}"
                : null;
            fila.Nombre = Recortar($"{celda("Apellido")}, {celda("Nombre")}".Trim(' ', ','), 200);
            return vm;
        }

        /// <summary>
        /// Crea las filas sin errores, en orden (en Categorías, primero las principales: sus subcategorías las necesitan), con el alta
        /// de siempre. Cada fila queda creada, en conflicto o con el error del servicio. No abre transacción: la del llamador.
        /// </summary>
        /// <param name="conflicto">Lo que se le dice a una fila cuyo código, CUIT o documento ya existe (después del mensaje del
        /// alta). Null: el de «Dar de alta», que manda a «Cambiar datos».</param>
        internal async Task CrearFilasAltaAsync(
            EntidadMaestra entidad, IReadOnlyList<FilaAlta> filas, ReferenciasAlta refs, string usuario, CancellationToken ct,
            string? conflicto = null)
        {
            var altas = ActivatorUtilities.CreateInstance<AltaMaestros>(_servicios);
            refs.Creadas.Clear();
            var orden = entidad == EntidadMaestra.Categoria ? filas.OrderBy(f => f.Padre != null).ThenBy(f => f.Numero) : filas.OrderBy(f => f.Numero);
            foreach (var fila in orden.ToList())
            {
                if (fila.Errores.Count > 0 || fila.Formulario == null)
                    continue;
                if (fila.Formulario is CategoriaViewModel { } sub && fila.Padre is { } padre)
                {
                    if (refs.Creadas.TryGetValue(padre, out var creada))
                        sub.ParentId = creada;
                    else if (refs.Catalogo.CategoriaPorCodigo.TryGetValue(padre, out var existente))
                        sub.ParentId = existente.Id;
                    else
                    {
                        fila.Errores.Add(new ErrorAlta(AltasPlanilla.ColumnaDe(entidad, "ParentId"),
                            $"La categoría padre «{padre}» no se puede crear: corregí su fila."));
                        fila.Accion = AccionImportacionItem.Error;
                        continue;
                    }
                }

                ResultadoAlta resultado;
                try
                {
                    resultado = fila.Formulario switch
                    {
                        CategoriaViewModel categoria => await altas.CategoriaAsync(categoria, usuario, ct),
                        MarcaViewModel marca => await altas.MarcaAsync(marca, usuario, ct),
                        ProveedorViewModel proveedor => await altas.ProveedorAsync(proveedor, usuario, ct),
                        // Planilla única: el precio de un producto inactivo no se valida (DEC-04); en «Dar de alta», nada.
                        ProductoViewModel producto => await altas.ProductoAsync(producto, null, usuario, fila.IgnorarEnFormulario, ct),
                        _ => await altas.ClienteAsync((ClienteViewModel)fila.Formulario, usuario, ct),
                    };
                }
                catch (InvalidOperationException ex) when (!ImportadorMaestrosService.EsFallaDeBase(ex))
                {
                    // Una regla del servicio (la misma CUIL en otro cliente, una subcategoría de otra categoría): esa fila no se crea.
                    resultado = new ResultadoAlta(AccionImportacionItem.Error, null, Recortar(ex.Message, 500));
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }

                fila.Accion = resultado.Accion;
                fila.EntidadId = resultado.EntidadId;
                if (resultado.Creado)
                {
                    if (fila.Formulario is CategoriaViewModel { ParentId: null } principal)
                        refs.Creadas[principal.Codigo] = resultado.EntidadId!.Value;
                    continue;
                }
                fila.Errores.Add(new ErrorAlta(resultado.Accion == AccionImportacionItem.Conflicto ? ColumnaClave(entidad) : null,
                    resultado.Accion == AccionImportacionItem.Conflicto
                        ? $"{resultado.Mensaje} {conflicto ?? "La planilla solo crea registros nuevos: para cambiar el que ya existe, usá «Cambiar datos»."}"
                        : resultado.Mensaje ?? "No se pudo crear."));
            }
        }

        /// <summary>
        /// La vista previa: prueba el alta de cada fila dentro de una transacción que siempre se revierte. Así la vista previa ve lo
        /// mismo que verá «Aplicar» (incluidas las reglas de cada servicio) sin crear nada.
        /// </summary>
        private async Task ProbarAltasAsync(EntidadMaestra entidad, List<FilaAlta> filas, ReferenciasAlta refs, string usuario, CancellationToken ct)
        {
            if (filas.All(f => f.Errores.Count > 0))
                return;
            // Nada de lo probado se revalida en Calidad de datos: se revierte.
            _db.RevalidacionCalidadSuspendida = true;
            try
            {
                // Sin confirmar: al salir del bloque la transacción se revierte, también si una fila falló con la base.
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                await CrearFilasAltaAsync(entidad, filas, refs, usuario, ct);
            }
            finally
            {
                _db.ChangeTracker.Clear();
                _db.RevalidacionCalidadSuspendida = false;
            }
            foreach (var fila in filas)
                fila.EntidadId = null;
        }

        /// <summary>Lo que queda de una fila de alta: creada (o se crearía), en conflicto o con error.</summary>
        private static AccionImportacionItem AccionAlta(FilaAlta fila) =>
            fila.Errores.Count == 0 && fila.Accion == AccionImportacionItem.Crear
                ? AccionImportacionItem.Crear
                : fila.Accion == AccionImportacionItem.Conflicto ? AccionImportacionItem.Conflicto : AccionImportacionItem.Error;

        private static ImportacionLoteItem ItemAlta(EntidadMaestra entidad, FilaAlta fila)
        {
            var accion = AccionAlta(fila);
            return new ImportacionLoteItem
            {
                Fila = fila.Numero,
                EntidadTipo = entidad,
                Accion = accion,
                // Los avisos (planilla única) van después de los errores; en «Dar de alta» no hay avisos y todo queda como antes.
                Mensaje = Mensaje(fila.Errores.Concat(fila.Avisos).Select(e => e.Texto)),
                CambiosJson = JsonSerializer.Serialize(
                    new DetalleAltaPlanilla(fila.Nombre, fila.Clave, fila.Celdas, fila.Errores, fila.Avisos.Count > 0 ? fila.Avisos : null), Json),
            };
        }

        /// <summary>Al aplicar, lo que cambió desde la vista previa queda en cada fila (fuera de la transacción revertida).</summary>
        private async Task GuardarFilasAltaAsync(EntidadMaestra entidad, int loteId, IReadOnlyList<FilaAlta> filas, CancellationToken ct)
        {
            var porItem = filas.ToDictionary(f => f.ItemId);
            foreach (var item in await _db.ImportacionLoteItems.Where(i => i.ImportacionLoteId == loteId).ToListAsync(ct))
            {
                var nuevo = ItemAlta(entidad, porItem[item.Id]);
                item.Accion = nuevo.Accion;
                item.Mensaje = nuevo.Mensaje;
                item.CambiosJson = nuevo.CambiosJson;
            }
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, ct);
            lote.Creados = filas.Count(f => f.Errores.Count == 0);
            lote.Conflictos = filas.Count(f => f.Errores.Count > 0 && f.Accion == AccionImportacionItem.Conflicto);
            lote.Errores = filas.Count(f => f.Errores.Count > 0 && f.Accion != AccionImportacionItem.Conflicto);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
        }

        private static DetalleAltaPlanilla DetalleAlta(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleAltaPlanilla>(item.CambiosJson, Json))
            ?? new DetalleAltaPlanilla(string.Empty, null, [], []);

        private static string ColumnaClave(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Proveedor => "CUIT",
            EntidadMaestra.Cliente => "Número de documento",
            _ => "Código",
        };

        private static string Usuario(string? usuario) => string.IsNullOrWhiteSpace(usuario) ? "planilla" : usuario;

        /// <summary>Pasa el lote de <paramref name="desde"/> a En curso de forma atómica (una sola vez). Devuelve las filas tomadas.</summary>
        private Task<int> TomarLoteAsync(int loteId, EstadoImportacionLote desde, CancellationToken ct) =>
            _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == desde)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Estado, EstadoImportacionLote.EnCurso), ct);

        private Task CerrarDeshacerAsync(int loteId, CancellationToken ct)
        {
            var ahora = DateTime.UtcNow;
            var resumen = JsonSerializer.Serialize(new ResumenDeshacer(ahora, ahora, 0, []), Json);
            return _db.ImportacionLotes
                .Where(l => l.Id == loteId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Estado, EstadoImportacionLote.Deshecho)
                    .SetProperty(l => l.Resumen, resumen), ct);
        }

        /// <summary>Lo que impidió deshacer, para mostrarlo en la planilla (el lote sigue aplicado: la transacción se revirtió).</summary>
        private Task GuardarBloqueosAsync(int loteId, List<BloqueoDeshacer> bloqueos, CancellationToken ct)
        {
            var ordenados = bloqueos.OrderBy(b => b.Fila).ToList();
            var resumen = JsonSerializer.Serialize(
                new ResumenDeshacer(DateTime.UtcNow, null, ordenados.Count, ordenados.Take(MaximoBloqueosGuardados).ToList()), Json);
            return _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == EstadoImportacionLote.Aplicado)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Resumen, resumen), ct);
        }

        // ---- Uso de lo creado (Q-14) ----------------------------------------------------------------------------------------

        private static readonly MethodInfo MetodoReferencias =
            typeof(PlanillaService).GetMethod(nameof(ReferenciasAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

        /// <summary>
        /// Qué registros de <paramref name="ids"/> ya se usaron: cualquier fila de otra tabla que los referencia (ventas, cotizaciones,
        /// órdenes de compra, créditos, pagos, movimientos de stock, documentos, listas de precios, unidades, productos…). Se recorren
        /// las claves foráneas del modelo, así un uso nuevo queda cubierto sin tocar esto. Un movimiento (venta, compra, crédito…) cuenta
        /// aunque se haya dado de baja: es historia. Un maestro dado de baja (un producto de la categoría) ya no cuenta, como en la baja
        /// por pantalla. Una subcategoría creada por la misma planilla no cuenta como uso de su categoría. Lo que el sistema genera solo
        /// (<see cref="Derivadas"/>) tampoco: si no, un producto nuevo, que nace sin stock, no se podría deshacer nunca.
        /// </summary>
        private async Task<List<(int Id, string Motivo)>> UsosAsync(
            EntidadMaestra entidad, IReadOnlyCollection<int> ids, IReadOnlyCollection<int> delLote, CancellationToken ct)
        {
            var tipo = TipoDe(entidad);
            var principal = _db.Model.FindEntityType(tipo)
                            ?? throw new InvalidOperationException($"El modelo no tiene la entidad {tipo.Name}.");
            var usos = new Dictionary<int, SortedSet<string>>();
            foreach (var fk in principal.GetReferencingForeignKeys())
            {
                var dependiente = fk.DeclaringEntityType;
                if (dependiente.IsOwned() || dependiente.HasSharedClrType || fk.Properties.Count != 1 || !fk.PrincipalKey.IsPrimaryKey()
                    || Derivadas.Contains(dependiente.ClrType))
                    continue;
                var propiedad = fk.Properties[0];
                if ((Nullable.GetUnderlyingType(propiedad.ClrType) ?? propiedad.ClrType) != typeof(int))
                    continue;
                var mismoTipo = dependiente.ClrType == tipo;
                var soloVigentes = EsMaestro(dependiente.ClrType) && dependiente.FindProperty("IsDeleted") != null;
                var consulta = (Task<List<int>>)MetodoReferencias.MakeGenericMethod(dependiente.ClrType, propiedad.ClrType)
                    .Invoke(this, [propiedad.Name, ids, mismoTipo ? delLote.ToHashSet() : null, soloVigentes, ct])!;
                foreach (var id in await consulta)
                {
                    if (!usos.TryGetValue(id, out var etiquetas))
                        usos[id] = etiquetas = new SortedSet<string>(StringComparer.Ordinal);
                    etiquetas.Add(Etiqueta(dependiente.ClrType, tipo));
                }
            }
            return usos.Select(u => (u.Key, $"Ya se usó: tiene {string.Join(", ", u.Value)}.")).ToList();
        }

        /// <summary>
        /// Los ids de <paramref name="ids"/> que alguna fila de <typeparamref name="TDependiente"/> referencia por
        /// <paramref name="propiedad"/>. Con <paramref name="excluir"/> (una referencia a la misma tabla), las filas con esos Id no
        /// cuentan (se filtran en memoria: la lista puede pasar del máximo de parámetros de una consulta). Con
        /// <paramref name="soloVigentes"/>, las dadas de baja tampoco.
        /// </summary>
        private async Task<List<int>> ReferenciasAsync<TDependiente, TClave>(
            string propiedad, IReadOnlyCollection<int> ids, IReadOnlySet<int>? excluir, bool soloVigentes, CancellationToken ct)
            where TDependiente : class
        {
            var claves = ids.Select(i => (TClave)(object)i).ToList();
            var consulta = _db.Set<TDependiente>().IgnoreQueryFilters().AsNoTracking()
                .Where(e => claves.Contains(EF.Property<TClave>(e, propiedad)));
            if (soloVigentes)
                consulta = consulta.Where(e => !EF.Property<bool>(e, "IsDeleted"));
            List<TClave> usados;
            if (excluir == null)
                usados = await consulta.Select(e => EF.Property<TClave>(e, propiedad)).Distinct().ToListAsync(ct);
            else
                usados = (await consulta.Select(e => new { Id = EF.Property<int>(e, "Id"), Clave = EF.Property<TClave>(e, propiedad) }).ToListAsync(ct))
                    .Where(r => !excluir.Contains(r.Id)).Select(r => r.Clave).Distinct().ToList();
            return usados.Where(v => v != null).Select(v => (int)(object)v!).ToList();
        }

        /// <summary>
        /// Registros que no son uso de negocio:
        /// <list type="bullet">
        /// <item>la alerta de stock agotado que el sistema crea para todo producto nuevo; dado de baja el producto, su alerta deja de
        /// mostrarse, porque el listado de alertas excluye los productos dados de baja, igual que en la baja por pantalla;</item>
        /// <item>las características del propio producto, por ejemplo sus códigos de barras, que se crean con él (también por la
        /// planilla única).</item>
        /// </list>
        /// </summary>
        private static readonly HashSet<Type> Derivadas = [typeof(AlertaStock), typeof(ProductoCaracteristica)];

        private static bool EsMaestro(Type tipo) =>
            tipo == typeof(Categoria) || tipo == typeof(Marca) || tipo == typeof(Proveedor) || tipo == typeof(Producto) || tipo == typeof(Cliente);

        private static Type TipoDe(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Categoria => typeof(Categoria),
            EntidadMaestra.Marca => typeof(Marca),
            EntidadMaestra.Proveedor => typeof(Proveedor),
            EntidadMaestra.Producto => typeof(Producto),
            EntidadMaestra.Cliente => typeof(Cliente),
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null),
        };

        private static string Etiqueta(Type dependiente, Type principal) => dependiente.Name switch
        {
            nameof(Venta) or nameof(VentaDetalle) => "ventas",
            nameof(Cotizacion) or nameof(CotizacionDetalle) => "cotizaciones",
            nameof(OrdenCompra) or nameof(OrdenCompraDetalle) => "órdenes de compra",
            nameof(MovimientoStock) => "movimientos de stock",
            nameof(Credito) => "créditos",
            nameof(PagoProveedor) => "pagos",
            nameof(ComprobanteProveedor) => "comprobantes",
            nameof(AnticipoProveedor) => "anticipos",
            nameof(DocumentoCliente) => "documentos",
            nameof(ProductoPrecioLista) => "precios en listas de precios",
            nameof(ProductoUnidad) => "unidades",
            nameof(Devolucion) => "devoluciones",
            nameof(PrecioHistorico) => "historial de precios",
            nameof(Producto) => "productos",
            nameof(Categoria) when principal == typeof(Categoria) => "subcategorías",
            nameof(Marca) when principal == typeof(Marca) => "submarcas",
            _ => "registros de «" + string.Concat(dependiente.Name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString())) + "»",
        };

        /// <summary>En Categorías, las subcategorías se dan de baja antes que sus principales (el servicio no da de baja una con hijas).</summary>
        private async Task<List<int>> OrdenDeBajaAsync(EntidadMaestra entidad, List<int> ids, CancellationToken ct)
        {
            if (entidad != EntidadMaestra.Categoria)
                return ids.Order().ToList();
            var padres = new Dictionary<int, int?>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var c in await _db.Categorias.IgnoreQueryFilters().AsNoTracking().Where(c => tanda.Contains(c.Id))
                             .Select(c => new { c.Id, c.ParentId }).ToListAsync(ct))
                    padres[c.Id] = c.ParentId;
            return ids.OrderBy(id => padres.GetValueOrDefault(id) == null).ThenBy(id => id).ToList();
        }

        /// <summary>Baja lógica con el servicio del maestro (sus mismas reglas que la baja por pantalla).</summary>
        private Task DarDeBajaAsync(EntidadMaestra entidad, int id) => entidad switch
        {
            EntidadMaestra.Categoria => _servicios.GetRequiredService<ICategoriaService>().DeleteAsync(id),
            EntidadMaestra.Marca => _servicios.GetRequiredService<IMarcaService>().DeleteAsync(id),
            EntidadMaestra.Proveedor => _servicios.GetRequiredService<IProveedorService>().DeleteAsync(id),
            EntidadMaestra.Producto => _servicios.GetRequiredService<IProductoService>().DeleteAsync(id),
            EntidadMaestra.Cliente => _servicios.GetRequiredService<IClienteService>().DeleteAsync(id),
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null),
        };
    }
}
