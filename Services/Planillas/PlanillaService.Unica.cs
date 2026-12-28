using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Q-43, «Subir planilla»: la planilla única de cada maestro (<see cref="PlanillaUnica"/>). Cada fila modifica un registro que ya
    /// existe o crea uno nuevo.
    /// <list type="bullet">
    /// <item>Cómo se identifica cada fila, en orden: con Id y su «Control» firmado, modifica ese registro (un Id sin firma o con la de
    /// otro es un error); sin Id, si su clave natural real ya existe (código; tipo y número de documento; CUIT real), modifica ese
    /// registro, con la huella de sus datos de hoy; si no, crea. El CUIT provisional nunca es clave: siempre crea.</item>
    /// <item>Las filas que modifican se leen con el motor de «Cambiar datos» (<see cref="InterpretarModificaciones"/>); las que crean,
    /// con el alta de cada maestro (<see cref="InterpretarFilasAlta"/> con <see cref="OpcionesAlta.Unica"/>).</item>
    /// <item>La vista previa prueba todo dentro de una transacción que se revierte, primero las modificaciones y después las altas: no
    /// cambia nada, pero ve exactamente qué fila no pasa y por qué.</item>
    /// <item>«Aplicar» hace todo junto o nada (también las modificaciones), una sola vez y solo quien la subió, con los datos de ese
    /// momento. Calidad de datos revalida lo creado y lo modificado una sola vez, al confirmar (<c>CalidadDatosAlGuardar</c>).</item>
    /// <item>«Deshacer» (§1.10) también es todo junto o nada: vuelve lo modificado a sus datos de antes y da de baja lo creado, salvo
    /// que algo creado ya se haya usado o algo modificado haya cambiado después (<see cref="DeshacerUnicaAsync"/>).</item>
    /// </list>
    /// </summary>
    public sealed partial class PlanillaService
    {
        /// <summary>§1.12: una planilla «Cambiar datos» o «Dar de alta» bajada antes de la planilla única.</summary>
        public const string MensajePlanillaDeAntes = "Es la planilla de antes: bajá la nueva en el paso 1 y pasale tus datos.";

        /// <summary>
        /// En la vista previa, una fila que crea y el alta encuentra el mismo registro (la búsqueda por clave no lo vio: por ejemplo,
        /// otra forma del mismo documento). Se crea toda junta o nada, así que se corrige la fila.
        /// </summary>
        internal const string MensajeConflictoVistaPrevia =
            "Si es el mismo registro, descargalo en la planilla y cambialo en su fila (con su Id).";

        /// <summary>§1.5: en un producto que ya existe, el costo, el precio y la alícuota no cambian con esta planilla.</summary>
        internal const string MensajeSoloAlCrearPrecios =
            "El costo, el precio y la alícuota no cambian con esta planilla: usá la planilla de costos y precios.";

        /// <summary>Para quien llame a la vista previa o al aplicar de «Cambiar datos» con el perfil de la planilla única.</summary>
        private const string MensajeSoloUnica = "La planilla única se sube y se aplica con «Subir planilla».";

        // ---- Bajar ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// La planilla única del maestro. Con <paramref name="vacia"/> (o sin <paramref name="ids"/>), vacía y sin proteger, para una
        /// carga inicial. Si no, los registros pedidos, en ese orden, cada uno con su Id, su clave, lo que se puede cambiar, su estado
        /// y su firma; las columnas «solo al crear», vacías (así nunca muestra el costo). Protegida: el Id y la firma, bloqueados; el
        /// resto, libre (también para sumar filas nuevas). Un Id que ya no existe se omite.
        /// </summary>
        public async Task<ContenidoPlanilla> ArmarUnicaAsync(
            EntidadMaestra entidad, IReadOnlyList<int>? ids, bool vacia, CancellationToken ct = default)
        {
            var columnas = PlanillaUnica.Columnas(entidad);
            var filas = new List<IReadOnlyList<string>>();
            var proteger = !vacia && ids != null;
            if (proteger && ids!.Count > 0)
            {
                var campos = PerfilPlanilla.Unica.Campos(entidad);
                var actuales = await CargarAsync(PlantillaCorreccion.De(entidad), ids, ct);
                foreach (var id in ids)
                    if (actuales.TryGetValue(id, out var actual))
                        filas.Add(columnas.Select(c => CeldaUnica(entidad, c, actual, campos)).ToList());
            }
            return new ContenidoPlanilla(PlanillaUnica.Titulo(entidad), PlanillaUnica.ColumnasPlanilla(entidad), filas,
                PlanillaUnica.Pasos(entidad), await ListasUnicaAsync(entidad, ct), proteger) { FilasParaCompletar = MaximoFilas };
        }

        private string CeldaUnica(EntidadMaestra entidad, ColumnaUnica columna, RegistroCorregible actual, IReadOnlyList<CampoCorreccion> campos) =>
            columna.Papel switch
            {
                PapelColumnaUnica.Id => actual.Id.ToString(CultureInfo.InvariantCulture),
                PapelColumnaUnica.Control => Firmar(PerfilPlanilla.Unica, entidad, campos, actual),
                PapelColumnaUnica.SoloAlta => string.Empty,
                _ when columna.Campo != null => actual.Valores[columna.Campo.Clave],
                PapelColumnaUnica.Clave => (columna.Clave, actual.Entidad) switch
                {
                    ("TipoDocumento", Cliente c) => TiposDocumentoIdentidad.NormalizarTipo(c.TipoDocumento) ?? TiposDocumentoIdentidad.Dni,
                    ("NumeroDocumento", Cliente c) => c.NumeroDocumento,
                    _ => actual.Codigo?.Trim() ?? string.Empty,
                },
                _ => string.Empty,
            };

        /// <summary>
        /// Las listas de valores válidos de la planilla. La condición frente al IVA suma «Pendiente de determinar», que la planilla única
        /// acepta al crear (Q-43); la lista de «Cambiar datos» y de Calidad de datos no la tiene.
        /// </summary>
        private async Task<Dictionary<string, IReadOnlyList<ValorLista>>> ListasUnicaAsync(EntidadMaestra entidad, CancellationToken ct)
        {
            var listas = await ListasAsync(PlanillaUnica.Columnas(entidad).Select(c => c.Lista), ct);
            if (listas.TryGetValue(PlantillaCorreccion.ListaCondicionIva, out var condiciones))
                listas[PlantillaCorreccion.ListaCondicionIva] =
                [
                    .. condiciones,
                    new ValorLista(CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar),
                        "Si no la sabés, al crear: Calidad de datos la marca para completarla."),
                ];
            return listas;
        }

        /// <summary>
        /// Las filas con error de la planilla, con las celdas como vinieron (el Id y el «Control» de las que modifican, así vuelven a
        /// encontrar su registro) y qué corregir en una última columna, que al subirla no se lee. Null si la planilla no es de este
        /// usuario o no tiene filas rechazadas.
        /// </summary>
        public async Task<ContenidoPlanilla?> ErroresUnicaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Planilla, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var rechazadas = (await ItemsAsync(loteId, ct)).Where(i => EsRechazada(i.Accion)).ToList();
            if (rechazadas.Count == 0)
                return null;

            var cantidad = PlanillaUnica.Columnas(entidad).Count;
            var filas = rechazadas.Select(i =>
            {
                var detalle = DetalleUnica(i);
                var celdas = Rellenar(detalle.Celdas, cantidad).ToList();
                var corregir = detalle.Errores.Count > 0 ? string.Join(" ", detalle.Errores.Select(e => e.Texto)) : i.Mensaje ?? string.Empty;
                celdas.Add(corregir);
                return (IReadOnlyList<string>)celdas;
            }).ToList();
            var columnas = PlanillaUnica.ColumnasPlanilla(entidad).ToList();
            columnas.Add(new ColumnaPlanilla(AltasPlanilla.EncabezadoCorregir,
                Ayuda: "Lo que hay que corregir en la fila. Podés dejar esta columna: al subir la planilla no se lee."));
            return new ContenidoPlanilla($"{PlanillaUnica.Titulo(entidad)}: filas para corregir", columnas, filas, PlanillaUnica.Pasos(entidad),
                await ListasUnicaAsync(entidad, ct), Proteger: true) { FilasParaCompletar = MaximoFilas };
        }

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla única y arma la vista previa sin cambiar ningún maestro: guarda el lote (<see cref="TipoImportacionLote.Planilla"/>)
        /// en estado <see cref="EstadoImportacionLote.Simulado"/>, con una fila por renglón: la que crea, con lo que lee el alta del
        /// maestro; la que modifica, con lo que cambia. Devuelve el Id del lote o el motivo por el que el archivo no se pudo leer (en
        /// ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararUnicaAsync(
            EntidadMaestra entidad, string? nombreArchivo, Stream contenido, string? usuario, PermisosPlanillaUnica permisos,
            CancellationToken ct = default)
        {
            var perfil = PerfilPlanilla.Unica;
            if (!perfil.Entidades.Contains(entidad))
                return (null, "Este maestro no tiene «Subir planilla».");
            if (!permisos.Crear && !permisos.Editar)
                return (null, $"Tu rol no permite crear ni editar {PluralMinuscula(entidad)}.");

            var bytes = await LeerHastaAsync(contenido, perfil.MaximoBytes, ct);
            if (bytes == null)
                return (null, $"El archivo pasa de {perfil.MaximoEnTexto}. Dividí la planilla en partes y subilas de a una.");
            var (hoja, errorLectura) = await LectorPlanilla.LeerAsync(bytes, MaximoFilas, ct);
            if (hoja == null)
                return (null, errorLectura);

            var encabezado = hoja.Filas[0].Celdas.Select(c => c.Trim()).ToList();
            var esperado = PlanillaUnica.Encabezados(entidad);
            // La planilla de las filas para corregir trae una columna más al final, que no se lee.
            bool ConCorregir(IReadOnlyList<string> columnas) =>
                encabezado.Count == columnas.Count + 1 && encabezado[^1] == AltasPlanilla.EncabezadoCorregir;
            bool Coincide(IReadOnlyList<string> columnas) =>
                (ConCorregir(columnas) ? encabezado.Take(columnas.Count) : encabezado).SequenceEqual(columnas, StringComparer.Ordinal);
            // Una planilla bajada antes de sumarse columnas (los códigos de área del cliente) se sube igual: sin esas celdas.
            var anterior = perfil.EncabezadosAnteriores(entidad);
            var deAntes = anterior != null && !Coincide(esperado) && Coincide(anterior);
            var conCorregir = ConCorregir(deAntes ? anterior! : esperado);
            if (!deAntes && !Coincide(esperado))
                return (null, OtraPlanillaUnica(entidad, encabezado)
                    ?? "Las columnas no coinciden con la planilla. Bajala de nuevo en el paso 1 y no agregues, quites ni muevas "
                       + "columnas (guardala como libro de Excel o como CSV separado por punto y coma).");

            var datos = hoja.Filas.Skip(1).Select(f => deAntes ? AlEncabezadoActual(f, anterior!, esperado) : f).ToList();
            if (datos.Count == 0)
                return (null, "La planilla no tiene filas: escribí un registro por fila, desde la fila 2.");
            if (datos.Count > MaximoFilas)
                return (null, $"La planilla tiene {datos.Count:N0} filas; el máximo es {MaximoFilas:N0}. Dividila en partes y subilas de a una.");

            List<FilaUnica> filas;
            try
            {
                filas = await InterpretarUnicaAsync(entidad, datos, hoja.Ansi, conCorregir, permisos, Usuario(usuario),
                    deAntes ? perfil.CamposAnteriores(entidad) : null, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo preparar la vista previa de una planilla única de {Entidad}", entidad);
                return (null, "No se pudo preparar la vista previa. Probá de nuevo en unos minutos.");
            }

            var items = filas.Select(f => ItemUnica(entidad, f)).ToList();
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
                Items = items,
            };
            Contar(lote, items);
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de planilla única {LoteId} ({Entidad}): {Filas} filas, {Crear} para crear, {Modificar} para modificar, {Conflictos} en conflicto, {Errores} con error",
                lote.Id, entidad, lote.TotalFilas, lote.Creados, lote.Modificados, lote.Conflictos, lote.Errores);
            return (lote.Id, null);
        }

        /// <summary>
        /// Si el encabezado es el de otra planilla, qué hacer: §1.12, las planillas «Cambiar datos» y «Dar de alta» de antes se rechazan;
        /// la planilla única de otro maestro y la de Calidad de datos, dónde se suben.
        /// </summary>
        private static string? OtraPlanillaUnica(EntidadMaestra entidad, IReadOnlyList<string> encabezado)
        {
            var sinCorregir = encabezado.Count > 0 && encabezado[^1] == AltasPlanilla.EncabezadoCorregir
                ? encabezado.Take(encabezado.Count - 1).ToList()
                : encabezado;
            foreach (var otra in PlanillaUnica.Entidades)
            {
                var deAntes = (PerfilPlanilla.Datos.Entidades.Contains(otra) && PerfilPlanilla.Datos.EsEncabezado(otra, encabezado))
                              || sinCorregir.SequenceEqual(AltasPlanilla.Encabezados(otra), StringComparer.Ordinal);
                if (deAntes)
                    return otra == entidad
                        ? MensajePlanillaDeAntes
                        : $"Es la planilla de antes, de {PluralMinuscula(otra)}: bajá la nueva desde {PlanillasUi.DondeSeImporta(otra)}.";
            }
            foreach (var otra in PlanillaUnica.Entidades.Where(e => e != entidad))
                if (PerfilPlanilla.Unica.EsEncabezado(otra, sinCorregir))
                    return $"Esta planilla es de {PluralMinuscula(otra)}: subila desde {PerfilPlanilla.Unica.DondeSeSube(otra)}.";
            return OtraPlanilla(PerfilPlanilla.Unica, entidad, encabezado);
        }

        /// <summary>Una fila de la planilla única: la que crea lleva <see cref="Alta"/>; la que modifica, <see cref="Modificacion"/>.</summary>
        private sealed class FilaUnica
        {
            public required int Numero { get; init; }
            public FilaAlta? Alta { get; init; }
            public FilaLeida? Modificacion { get; init; }
        }

        /// <summary>
        /// Identifica cada fila (§1.1), la lee como modificación o como alta, controla lo que cruza filas y lo prueba todo en una
        /// transacción que se revierte.
        /// </summary>
        private async Task<List<FilaUnica>> InterpretarUnicaAsync(
            EntidadMaestra entidad, IReadOnlyList<FilaPlanilla> datos, bool ansi, bool conCorregir, PermisosPlanillaUnica permisos,
            string usuario, IReadOnlyList<CampoCorreccion>? camposAnteriores, CancellationToken ct)
        {
            var perfil = PerfilPlanilla.Unica;
            var columnas = PlanillaUnica.Columnas(entidad);
            var indice = columnas.Select((c, i) => (c.Clave, i)).ToDictionary(p => p.Clave, p => p.i, StringComparer.Ordinal);
            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = perfil.Campos(entidad);
            var plural = PluralMinuscula(entidad);

            // 1. Qué hace cada fila: con Id, modifica; sin Id, modifica si su clave ya existe y si no, crea.
            var existentes = await ClavesExistentesAsync(entidad, ct);
            var filas = datos.Select(r => LeerFilaUnica(entidad, r, columnas.Count, indice, conCorregir, existentes)).ToList();
            var dolarizado = entidad == EntidadMaestra.Producto && filas.Any(f => f.Alta != null) && await DolarizadoAsync(ct);
            foreach (var alta in filas.Select(f => f.Alta).OfType<FilaAlta>().Where(a => a.ErroresDeLectura.Count == 0))
            {
                // §1.11: sin «Crear», una fila nueva es un error de esa fila. §1.5: con la dolarización activa no se crean productos.
                if (!permisos.Crear)
                    alta.ErroresDeLectura.Add(new ErrorAlta(null, $"Tu rol no permite crear {plural}: esta fila no está en el ERP (no hay ninguno con su {ColumnaClave(entidad)})."));
                else if (dolarizado)
                    alta.ErroresDeLectura.Add(new ErrorAlta(null, MensajeAltaProductosDolarizada));
            }

            // 2. Las que modifican, con el motor de «Cambiar datos». Las encontradas por su clave se comparan con los datos de hoy.
            var modifican = filas.Select(f => f.Modificacion).OfType<FilaLeida>().ToList();
            MarcarRepetidas(modifican);
            var ids = modifican.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var actuales = await CargarAsync(plantilla, ids, ct);
            foreach (var fila in modifican.Where(f => f.PorClave))
                if (actuales.TryGetValue(fila.Id!.Value, out var actual))
                    fila.Version = Huella(campos, actual);
            if (camposAnteriores != null)
                ActualizarVersionAnterior(modifican, actuales, camposAnteriores, campos);
            var ctx = new ContextoCorreccion();
            await plantilla.CargarContextoAsync(_db, ctx, ct);
            var refs = await ReferenciasAltaAsync(entidad, ct);
            InterpretarModificaciones(perfil, entidad, plantilla, campos, campos.Select(c => indice[c.Clave]).ToList(), ctx, modifican,
                actuales, ansi, new PermisosCorreccion(permisos.Editar, CambiarImportes: false),
                (fila, actual) => RevisarModificacion(entidad, columnas, indice, refs, fila, actual));
            if (!permisos.Editar)
                foreach (var fila in modifican.Where(f => f.Cambios.Count > 0))
                {
                    fila.Cambios.Clear();
                    fila.Errores.Add($"Tu rol no permite editar {plural}: esta fila cambia uno que ya existe.");
                }

            // 3. Las que crean, con el alta del maestro (provisionales, Estado y sus columnas: OpcionesAlta.Unica).
            var altas = filas.Select(f => f.Alta).OfType<FilaAlta>().ToList();
            InterpretarFilasAlta(entidad, altas, refs, OpcionesAlta.Unica(entidad));

            // 4. Lo que cruza filas que modifican y filas que crean (§1.7 y §1.8).
            if (entidad == EntidadMaestra.Proveedor)
            {
                MarcarCuitRepetidoEntreFilas(modifican, altas);
                await AvisarPosiblesDuplicadosAsync(modifican, altas, actuales, ct);
            }

            // 5. La prueba: primero las modificaciones, después las altas, en una transacción que se revierte.
            await ProbarUnicaAsync(entidad, plantilla, campos, ctx, modifican, altas, refs, usuario, ct);

            // 6. Qué datos a completar resuelve o suma cada fila que modifica.
            await PreverAsync(perfil, entidad, plantilla, ctx, actuales, modifican.Where(f => f.Errores.Count == 0 && f.Cambios.Count > 0).ToList(), ct);
            return filas;
        }

        private FilaUnica LeerFilaUnica(
            EntidadMaestra entidad, FilaPlanilla renglon, int columnas, IReadOnlyDictionary<string, int> indice, bool conCorregir,
            IReadOnlyDictionary<string, int> existentes)
        {
            var crudas = renglon.Celdas;
            var celdas = Enumerable.Range(0, columnas)
                .Select(c => c < crudas.Length ? Recortar(crudas[c].Trim(), MaximoLargoCelda) : string.Empty)
                .ToArray();
            var errores = new List<string>();
            if (crudas.Length > columnas + (conCorregir ? 1 : 0))
                errores.Add("La fila tiene más columnas que el encabezado.");
            if (crudas.Take(columnas).Any(c => c.Length > MaximoLargoCelda))
                errores.Add($"La fila tiene una celda de más de {MaximoLargoCelda:N0} caracteres.");
            string Celda(string clave) => celdas[indice[clave]];

            var idEscrito = Celda(PlanillaUnica.ClaveId);
            int? porClave = idEscrito.Length == 0 && errores.Count == 0 && ClaveDeFila(entidad, Celda) is { } clave
                            && existentes.TryGetValue(clave, out var encontrado)
                ? encontrado
                : null;
            if (idEscrito.Length == 0 && porClave == null)
            {
                var alta = new FilaAlta { Numero = renglon.Numero, Celdas = celdas };
                alta.ErroresDeLectura.AddRange(errores.Select(e => new ErrorAlta(null, e)));
                return new FilaUnica { Numero = renglon.Numero, Alta = alta };
            }

            var fila = new FilaLeida { Numero = renglon.Numero, Celdas = celdas, PorClave = porClave != null, Nombre = NombreDeCeldas(entidad, Celda) };
            fila.Errores.AddRange(errores);
            if (errores.Count > 0)
                return new FilaUnica { Numero = renglon.Numero, Modificacion = fila };
            if (porClave is { } id)
            {
                fila.Id = id;
                return new FilaUnica { Numero = renglon.Numero, Modificacion = fila };
            }

            // §1.1.a: con Id, la firma de la fila tiene que ser de ese registro.
            var control = LeerFirma(PerfilPlanilla.Unica, Celda(PlanillaUnica.ClaveControl));
            if (control == null)
                fila.Errores.Add($"La fila tiene Id, pero la columna «{PerfilPlanilla.EncabezadoControl}» falta o fue modificada: descargá la "
                                 + "planilla de nuevo. Para crear un registro, dejá el Id vacío.");
            else if (control.Value.Entidad != entidad)
                fila.Errores.Add($"La fila es de {PluralMinuscula(control.Value.Entidad)}, no de {PluralMinuscula(entidad)}.");
            else if (idEscrito != control.Value.Id.ToString(CultureInfo.InvariantCulture))
                fila.Errores.Add($"El Id no coincide con la columna «{PerfilPlanilla.EncabezadoControl}»: no cambies el Id.");
            else
            {
                fila.Id = control.Value.Id;
                fila.Version = control.Value.Version;
            }
            return new FilaUnica { Numero = renglon.Numero, Modificacion = fila };
        }

        /// <summary>Para ubicar una fila con error aunque no se encuentre su registro.</summary>
        private static string? NombreDeCeldas(EntidadMaestra entidad, Func<string, string> celda)
        {
            var nombre = entidad switch
            {
                EntidadMaestra.Cliente => $"{celda("Apellido")}, {celda("Nombre")}".Trim(' ', ','),
                EntidadMaestra.Proveedor => celda("RazonSocial"),
                _ => celda("Nombre").Length > 0 ? celda("Nombre") : celda("Codigo"),
            };
            return nombre.Length > 0 ? Recortar(nombre, 200) : null;
        }

        /// <summary>
        /// Lo propio de una fila que modifica en la planilla única, con su registro ya encontrado. §1.6: con Id, la clave no se cambia
        /// (un código o documento distinto es un error; el CUIT del proveedor sí se corrige, es una columna que modifica). §1.5: lo que
        /// solo se usa al crear no cambia lo que ya existe; si difiere, se avisa sin frenar la fila.
        /// </summary>
        private static void RevisarModificacion(
            EntidadMaestra entidad, IReadOnlyList<ColumnaUnica> columnas, IReadOnlyDictionary<string, int> indice, ReferenciasAlta refs,
            FilaLeida fila, RegistroCorregible actual)
        {
            string Celda(string clave) => fila.Celdas[indice[clave]].Trim();
            if (!fila.PorClave)
            {
                if (actual.Entidad is Cliente cliente)
                {
                    if ((Celda("TipoDocumento").Length > 0 || Celda("NumeroDocumento").Length > 0)
                        && ClaveDeFila(entidad, Celda) != ClaveCliente(cliente.TipoDocumento, cliente.NumeroDocumento))
                        fila.Errores.Add("Tipo y número de documento: no son los del cliente de esta fila. El documento no se cambia con la planilla "
                                         + "(se corrige desde la pantalla del cliente); para otro cliente, usá una fila nueva sin Id.");
                }
                else if (entidad != EntidadMaestra.Proveedor && Celda("Codigo") is { Length: > 0 } codigo
                         && !string.Equals(codigo, actual.Codigo?.Trim(), StringComparison.OrdinalIgnoreCase))
                    fila.Errores.Add($"Código: no es el del registro de esta fila ({actual.Codigo?.Trim()}). El código no se cambia con la planilla; "
                                     + "para otro registro, usá una fila nueva sin Id.");
            }

            var preciosAvisados = false;
            foreach (var columna in columnas.Where(c => c.Papel == PapelColumnaUnica.SoloAlta))
            {
                var celda = Celda(columna.Clave);
                if (celda.Length == 0 || IgualAlRegistro(columna.Clave, celda, actual, refs))
                    continue;
                if (entidad == EntidadMaestra.Producto && columna.Clave is "Alicuota" or "CostoConIva" or "PrecioVenta")
                {
                    if (!preciosAvisados)
                        fila.Avisos.Add(MensajeSoloAlCrearPrecios);
                    preciosAvisados = true;
                    continue;
                }
                fila.Avisos.Add($"{columna.Encabezado}: solo se usa al crear, así que no cambia en "
                                + $"{CalidadDatosUi.Concordar(entidad, "un", "una")} {CalidadDatosUi.Singular(entidad).ToLowerInvariant()} que ya existe.");
            }
        }

        /// <summary>Si una celda «solo al crear» dice lo mismo que el registro (así subir dos veces el mismo archivo no avisa nada).</summary>
        private static bool IgualAlRegistro(string clave, string celda, RegistroCorregible actual, ReferenciasAlta refs) => (actual.Entidad, clave) switch
        {
            (Producto p, "Alicuota") => refs.Alicuotas.TryGetValue(celda, out var alicuota) && alicuota.Id == p.AlicuotaIVAId,
            (Producto p, "CostoConIva") => PlantillaCorreccion.LeerImporte(celda, out var costo) == null && costo == p.PrecioCompra,
            (Producto p, "PrecioVenta") => PlantillaCorreccion.LeerImporte(celda, out var precio) == null && precio == p.PrecioVenta,
            (Producto p, "RequiereNumeroSerie") => PlantillaCorreccion.LeerSiNo(celda) == p.RequiereNumeroSerie,
            (Categoria c, "Padre") => refs.Catalogo.CategoriaPorCodigo.TryGetValue(celda, out var padre) && padre.Id == c.ParentId,
            (Cliente c, "CuilCuit") => PlantillaCorreccion.Digitos(celda) == PlantillaCorreccion.Digitos(c.CuilCuit),
            _ => false,
        };

        // ---- Claves naturales -----------------------------------------------------------------------------------------------

        /// <summary>
        /// La clave natural de una fila, normalizada como la de las altas (<see cref="FilaAlta.ClaveUnica"/>): el código en mayúsculas,
        /// el CUIT real (11 números, no el provisional) o el tipo y número de documento. Null si la fila no trae una clave real.
        /// </summary>
        private static string? ClaveDeFila(EntidadMaestra entidad, Func<string, string> celda) => entidad switch
        {
            EntidadMaestra.Cliente => TiposDocumentoIdentidad.Buscar(celda("TipoDocumento")) is { } tipo && celda("NumeroDocumento").Length > 0
                ? $"{tipo.Codigo}|{TiposDocumentoIdentidad.NormalizarNumero(tipo.Codigo, celda("NumeroDocumento"))}"
                : null,
            EntidadMaestra.Proveedor => CuitReal(celda("Cuit")),
            _ => celda("Codigo") is { Length: > 0 } codigo ? codigo.ToUpperInvariant() : null,
        };

        private static string? CuitReal(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto) || texto.Any(c => !char.IsDigit(c) && c is not ('-' or ' ' or '.')))
                return null;
            var cuit = PlantillaCorreccion.Digitos(texto);
            return cuit.Length == 11 && !ValoresProvisionales.EsCuitProvisional(cuit) ? cuit : null;
        }

        private static string? ClaveCliente(string? tipoGuardado, string? numero)
        {
            var tipo = TiposDocumentoIdentidad.NormalizarTipo(tipoGuardado) ?? TiposDocumentoIdentidad.Dni;
            var normalizado = TiposDocumentoIdentidad.NormalizarNumero(tipo, numero);
            return normalizado.Length > 0 ? $"{tipo}|{normalizado}" : null;
        }

        /// <summary>Las claves naturales reales de los registros vigentes del maestro (clave normalizada → Id).</summary>
        private async Task<Dictionary<string, int>> ClavesExistentesAsync(EntidadMaestra entidad, CancellationToken ct)
        {
            var claves = new Dictionary<string, int>(StringComparer.Ordinal);
            void Sumar(string? clave, int id)
            {
                if (clave != null)
                    claves.TryAdd(clave, id);
            }
            switch (entidad)
            {
                case EntidadMaestra.Cliente:
                    foreach (var c in await _db.Clientes.AsNoTracking().Where(c => !c.IsDeleted)
                                 .Select(c => new { c.Id, c.TipoDocumento, c.NumeroDocumento }).ToListAsync(ct))
                        Sumar(ClaveCliente(c.TipoDocumento, c.NumeroDocumento), c.Id);
                    break;
                case EntidadMaestra.Proveedor:
                    foreach (var p in await _db.Proveedores.AsNoTracking().Where(p => !p.IsDeleted).Select(p => new { p.Id, p.Cuit }).ToListAsync(ct))
                        Sumar(CuitReal(p.Cuit), p.Id);
                    break;
                case EntidadMaestra.Producto:
                    foreach (var p in await _db.Productos.AsNoTracking().Where(p => !p.IsDeleted).Select(p => new { p.Id, p.Codigo }).ToListAsync(ct))
                        Sumar(Codigo(p.Codigo), p.Id);
                    break;
                case EntidadMaestra.Categoria:
                    foreach (var c in await _db.Categorias.AsNoTracking().Where(c => !c.IsDeleted).Select(c => new { c.Id, c.Codigo }).ToListAsync(ct))
                        Sumar(Codigo(c.Codigo), c.Id);
                    break;
                case EntidadMaestra.Marca:
                    foreach (var m in await _db.Marcas.AsNoTracking().Where(m => !m.IsDeleted).Select(m => new { m.Id, m.Codigo }).ToListAsync(ct))
                        Sumar(Codigo(m.Codigo), m.Id);
                    break;
            }
            return claves;

            static string? Codigo(string? codigo) => string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim().ToUpperInvariant();
        }

        // ---- Entre filas (proveedores) --------------------------------------------------------------------------------------

        /// <summary>
        /// §1.7: el mismo CUIT real en una fila que lo cambia y en otra que crea (las repetidas entre las que modifican y entre las que
        /// crean ya las marca cada lectura).
        /// </summary>
        private static void MarcarCuitRepetidoEntreFilas(IReadOnlyList<FilaLeida> modifican, IReadOnlyList<FilaAlta> altas)
        {
            var porCuit = new Dictionary<string, List<(int Numero, bool Crea, Action<string> Error)>>(StringComparer.Ordinal);
            void Sumar(string cuit, int numero, bool crea, Action<string> error)
            {
                if (!porCuit.TryGetValue(cuit, out var conEse))
                    porCuit[cuit] = conEse = new();
                conEse.Add((numero, crea, error));
            }
            foreach (var fila in modifican.Where(f => f.Errores.Count == 0))
                foreach (var cambio in fila.Cambios.Where(c => c.Clave == "Cuit"))
                    Sumar(PlantillaCorreccion.Digitos(cambio.Despues), fila.Numero, false, m => fila.Errores.Add($"CUIT: {m}"));
            foreach (var alta in altas.Where(a => a.Errores.Count == 0 && a.ClaveUnica != null))
                Sumar(alta.ClaveUnica!, alta.Numero, true, m =>
                {
                    alta.Errores.Add(new ErrorAlta(ColumnaClave(EntidadMaestra.Proveedor), m));
                    alta.Accion = AccionImportacionItem.Error;
                });
            foreach (var (cuit, conEse) in porCuit.Where(p => p.Value.Any(x => x.Crea) && p.Value.Any(x => !x.Crea)))
            {
                var numeros = string.Join(", ", conEse.Select(x => x.Numero).Order());
                foreach (var fila in conEse)
                    fila.Error($"el mismo CUIT ({ValoresProvisionales.CuitParaMostrar(cuit)}) está en las filas {numeros}.");
            }
        }

        /// <summary>
        /// §1.8: una fila que crea un proveedor (o le cambia la razón social) con la misma razón social que otro, comparada como la
        /// compara Calidad de datos (<see cref="EvaluadorCalidad.TextoComparable"/>), cuando uno de los dos tiene el CUIT provisional:
        /// es un posible duplicado. Se avisa en la fila (contra el ERP y contra otras filas) y se aplica igual.
        /// </summary>
        private async Task AvisarPosiblesDuplicadosAsync(
            IReadOnlyList<FilaLeida> modifican, IReadOnlyList<FilaAlta> altas, IReadOnlyDictionary<int, RegistroCorregible> actuales,
            CancellationToken ct)
        {
            var candidatas = new List<(int Numero, int? Id, string Comparable, bool Provisional, Action<string> Aviso)>();
            foreach (var alta in altas.Where(a => a.Errores.Count == 0 && a.Formulario is ProveedorViewModel))
            {
                var vm = (ProveedorViewModel)alta.Formulario!;
                candidatas.Add((alta.Numero, null, EvaluadorCalidad.TextoComparable(vm.RazonSocial), ValoresProvisionales.EsCuitProvisional(vm.Cuit),
                    m => alta.Avisos.Add(new ErrorAlta(ColumnaRazonSocial, $"{m}: revisá que no sea el mismo proveedor (se crea igual y Calidad de datos lo marca)."))));
            }
            foreach (var fila in modifican.Where(f => f.Errores.Count == 0 && f.Id != null))
            {
                if (fila.Cambios.FirstOrDefault(c => c.Clave == "RazonSocial") is not { } razon || !actuales.TryGetValue(fila.Id!.Value, out var actual))
                    continue;
                var cuit = fila.Cambios.FirstOrDefault(c => c.Clave == "Cuit")?.Despues ?? ((Proveedor)actual.Entidad).Cuit;
                candidatas.Add((fila.Numero, fila.Id, EvaluadorCalidad.TextoComparable(razon.Despues),
                    ValoresProvisionales.EsCuitProvisional(PlantillaCorreccion.Digitos(cuit)),
                    m => fila.Avisos.Add($"{ColumnaRazonSocial}: {m}: revisá que no sea el mismo proveedor (se aplica igual y Calidad de datos lo marca).")));
            }
            candidatas.RemoveAll(c => c.Comparable.Length == 0);
            if (candidatas.Count == 0)
                return;

            var nombres = candidatas.Select(c => c.Comparable).ToHashSet(StringComparer.Ordinal);
            var enElErp = (await _db.Proveedores.AsNoTracking().Where(p => !p.IsDeleted)
                    .Select(p => new { p.Id, p.RazonSocial, p.Cuit }).ToListAsync(ct))
                .Select(p => (p.Id, p.RazonSocial, p.Cuit, Comparable: EvaluadorCalidad.TextoComparable(p.RazonSocial)))
                .Where(p => nombres.Contains(p.Comparable))
                .ToLookup(p => p.Comparable, StringComparer.Ordinal);
            foreach (var candidata in candidatas)
            {
                var delErp = enElErp[candidata.Comparable]
                    .Where(p => p.Id != candidata.Id && (candidata.Provisional || ValoresProvisionales.EsCuitProvisional(p.Cuit)))
                    .Select(p => p.RazonSocial.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (delErp.Count > 0)
                    candidata.Aviso($"Posible duplicado de «{delErp[0]}»" + (delErp.Count > 1 ? $" (y {delErp.Count - 1:N0} más)" : string.Empty));
                var otras = candidatas
                    .Where(o => o.Numero != candidata.Numero && o.Comparable == candidata.Comparable && (candidata.Provisional || o.Provisional))
                    .Select(o => o.Numero)
                    .Order()
                    .ToList();
                if (otras.Count > 0)
                    candidata.Aviso($"Posible duplicado de {(otras.Count == 1 ? "la fila" : "las filas")} {string.Join(", ", otras)}");
            }
        }

        private const string ColumnaRazonSocial = "Razón social";

        // ---- Prueba y lote --------------------------------------------------------------------------------------------------

        /// <summary>
        /// La prueba de la vista previa: guarda las modificaciones y después crea las altas, con los servicios de siempre, dentro de una
        /// transacción que siempre se revierte. Así la vista previa ve lo mismo que verá «Aplicar» (incluidas las reglas de cada
        /// servicio) sin cambiar nada. Lo probado no se revalida en Calidad de datos: se revierte.
        /// </summary>
        private async Task ProbarUnicaAsync(
            EntidadMaestra entidad, PlantillaCorreccion plantilla, IReadOnlyList<CampoCorreccion> campos, ContextoCorreccion ctx,
            IReadOnlyList<FilaLeida> modifican, List<FilaAlta> altas, ReferenciasAlta refs, string usuario, CancellationToken ct)
        {
            var aModificar = modifican.Where(f => f.Errores.Count == 0 && f.Cambios.Count > 0).ToList();
            if (aModificar.Count == 0 && altas.All(f => f.Errores.Count > 0))
                return;
            _db.RevalidacionCalidadSuspendida = true;
            try
            {
                // Sin confirmar: al salir del bloque la transacción se revierte, también si una fila falló con la base.
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var permisos = new PermisosCorreccion(EditarEntidad: true, CambiarImportes: false);
                foreach (var fila in aModificar)
                {
                    _db.ChangeTracker.Clear();
                    var (accion, mensaje) = await AplicarCambiosAsync(plantilla, campos, ctx, fila.Id, fila.Version, fila.Cambios, permisos,
                        fila.Numero, 0, ct);
                    _db.ChangeTracker.Clear();
                    if (accion == AccionImportacionItem.Modificar)
                        continue;
                    fila.Accion = accion;
                    fila.Errores.Add(mensaje ?? "No se pudo guardar este registro.");
                }
                await CrearFilasAltaAsync(entidad, altas, refs, usuario, ct, MensajeConflictoVistaPrevia);
            }
            finally
            {
                _db.ChangeTracker.Clear();
                _db.RevalidacionCalidadSuspendida = false;
            }
            foreach (var fila in altas)
                fila.EntidadId = null;
        }

        private static ImportacionLoteItem ItemUnica(EntidadMaestra entidad, FilaUnica fila)
        {
            if (fila.Alta is { } alta)
                return new ImportacionLoteItem
                {
                    Fila = alta.Numero,
                    EntidadTipo = entidad,
                    Accion = AccionAlta(alta),
                    Mensaje = Mensaje(alta.Errores.Concat(alta.Avisos).Select(e => e.Texto)),
                    CambiosJson = JsonSerializer.Serialize(DetalleDeAlta(alta), Json),
                };

            var modificacion = fila.Modificacion!;
            var accion = modificacion.Errores.Count > 0
                ? modificacion.Accion ?? AccionImportacionItem.Error
                : modificacion.Cambios.Count > 0 ? AccionImportacionItem.Modificar : AccionImportacionItem.SinCambios;
            return new ImportacionLoteItem
            {
                Fila = modificacion.Numero,
                EntidadTipo = entidad,
                EntidadId = modificacion.Id,
                Accion = accion,
                Mensaje = Mensaje(modificacion.Errores.Concat(modificacion.Avisos)),
                CambiosJson = JsonSerializer.Serialize(new DetalleFilaUnica(
                    Crea: false, modificacion.Nombre ?? string.Empty, Clave: null, modificacion.Celdas,
                    accion == AccionImportacionItem.Modificar ? modificacion.Cambios : [], modificacion.Resuelve, modificacion.Aparece,
                    modificacion.Errores.Select(e => new ErrorAlta(null, e)).ToList(), modificacion.Avisos.Select(a => new ErrorAlta(null, a)).ToList()), Json),
                VersionEsperada = modificacion.Version.Length > 0 ? modificacion.Version : null,
            };
        }

        private static DetalleFilaUnica DetalleDeAlta(FilaAlta alta) =>
            new(Crea: true, alta.Nombre, alta.Clave, alta.Celdas, [], [], [], alta.Errores.ToList(), alta.Avisos.ToList());

        private static DetalleFilaUnica DetalleUnica(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleFilaUnica>(item.CambiosJson, Json))
            ?? new DetalleFilaUnica(false, string.Empty, null, [], [], [], [], [], []);

        private static bool EsRechazada(AccionImportacionItem accion) => accion is AccionImportacionItem.Error or AccionImportacionItem.Conflicto
            or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado;

        private static void Contar(ImportacionLote lote, IReadOnlyCollection<ImportacionLoteItem> items)
        {
            lote.Creados = items.Count(i => i.Accion == AccionImportacionItem.Crear);
            lote.Modificados = items.Count(i => i.Accion == AccionImportacionItem.Modificar);
            lote.SinCambios = items.Count(i => i.Accion == AccionImportacionItem.SinCambios);
            lote.Conflictos = items.Count(i => i.Accion is AccionImportacionItem.Conflicto or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado);
            lote.Errores = items.Count(i => i.Accion == AccionImportacionItem.Error);
        }

        private static string[] Rellenar(string[] celdas, int cantidad) =>
            Enumerable.Range(0, cantidad).Select(c => c < celdas.Length ? celdas[c] : string.Empty).ToArray();

        private static string PluralMinuscula(EntidadMaestra entidad) => CalidadDatosUi.Plural(entidad).ToLowerInvariant();

        // ---- Consultar ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Una planilla de este usuario que se ve en <c>Planillas/Lote/{id}</c>: «Subir planilla» o una «Cambiar datos» de antes, sin sus
        /// filas. Sirve para elegir qué mostrar, aplicar, descartar o deshacer según su tipo. Null si no es de este usuario o es de otro tipo.
        /// </summary>
        public Task<ImportacionLote?> PlanillaDelMaestroAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            _db.ImportacionLotes.AsNoTracking().FirstOrDefaultAsync(l => l.Id == loteId && l.Usuario == usuario
                && (l.Tipo == TipoImportacionLote.Planilla || l.Tipo == TipoImportacionLote.Modificacion), ct);

        /// <summary>La planilla única con sus filas, si es de este usuario.</summary>
        public async Task<LotePlanillaViewModel?> ObtenerUnicaAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Planilla, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var altas = new List<FilaAltaVista>();
            var modificaciones = new List<FilaCorreccionVista>();
            foreach (var item in await ItemsAsync(loteId, ct))
            {
                var d = DetalleUnica(item);
                if (d.Crea)
                    altas.Add(new FilaAltaVista(item.Fila ?? 0, d.Nombre, d.Clave, item.Accion, item.Aplicado, item.EntidadId, d.Errores, d.Avisos));
                else
                    modificaciones.Add(new FilaCorreccionVista(item.Fila ?? 0, item.EntidadId, d.Nombre, item.Accion, item.Aplicado, d.Cambios,
                        d.Resuelve, d.Aparece, item.Mensaje));
            }
            return new LotePlanillaViewModel
            {
                Lote = lote,
                Entidad = entidad,
                Altas = altas,
                Modificaciones = modificaciones,
                Deshacer = ResumenDeshacerDe(lote),
            };
        }

        // ---- Aplicar --------------------------------------------------------------------------------------------------------

        /// <summary>§1.9: una fila que creaba y al aplicar encuentra su clave no pasa a modificar.</summary>
        internal const string MensajeCambioDesdeVistaPrevia =
            "Cambió desde la vista previa: subila de nuevo (ahora esta fila cambia el registro que ya existe).";

        private const string MensajeUnicaFallida = "No se pudo aplicar la planilla y no se cambió nada. Intentá de nuevo en unos minutos.";

        /// <summary>
        /// Aplica la vista previa: todo junto o nada, una sola vez (el lote pasa de Simulado a En curso dentro de la transacción) y solo
        /// quien la subió. Con los datos de ahora: cada modificación vuelve a controlar la versión de su registro y sus validaciones, y
        /// cada alta se vuelve a leer; una fila que creaba y ahora encuentra su clave no pasa a modificar. Si algo no pasa, no se
        /// aplica nada, cada fila dice su motivo y la planilla queda sin aplicar. Devuelve el lote aplicado o el motivo.
        /// </summary>
        public async Task<(ImportacionLote? Lote, string? Error)> AplicarUnicaAsync(
            int loteId, string? usuario, PermisosPlanillaUnica permisos, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Planilla, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (null, "No se encontró la vista previa.");
            if (lote.Estado != EstadoImportacionLote.Simulado)
                return (null, PrecioService.MensajePlanillaYaUsada);
            var items = await ItemsAsync(loteId, ct);
            var rechazadas = items.Count(i => EsRechazada(i.Accion));
            if (rechazadas > 0)
                return (null, (rechazadas == 1 ? "Una fila no se puede aplicar" : $"{rechazadas:N0} filas no se pueden aplicar")
                              + ". La planilla se aplica toda junta o nada: corregilas (podés bajar solo esas filas) y subila de nuevo.");
            var crean = items.Where(i => i.Accion == AccionImportacionItem.Crear).ToList();
            var modifican = items.Where(i => i.Accion == AccionImportacionItem.Modificar).ToList();
            if (crean.Count == 0 && modifican.Count == 0)
                return (null, "La planilla no trae nada para crear ni para cambiar.");
            // §1.11: los permisos se vuelven a controlar (pudieron cambiar desde la vista previa).
            if (crean.Count > 0 && !permisos.Crear)
                return (null, $"Tu rol no permite crear {PluralMinuscula(entidad)}: la planilla no se aplicó.");
            if (modifican.Count > 0 && !permisos.Editar)
                return (null, $"Tu rol no permite editar {PluralMinuscula(entidad)}: la planilla no se aplicó.");
            if (entidad == EntidadMaestra.Producto && crean.Count > 0 && await DolarizadoAsync(ct))
                return (null, MensajeAltaProductosDolarizada);

            // Tomado el lote, se termina aunque se cierre la pestaña: una transacción a medias no se deja colgada.
            var sinCorte = CancellationToken.None;
            var detalles = items.ToDictionary(i => i.Id, DetalleUnica);
            var cantidad = PlanillaUnica.Columnas(entidad).Count;
            var altas = crean.Select(i => new FilaAlta { Numero = i.Fila ?? 0, ItemId = i.Id, Celdas = Rellenar(detalles[i.Id].Celdas, cantidad) }).ToList();
            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = PerfilPlanilla.Unica.Campos(entidad);
            // Las modificaciones que ya no pasan: el ítem, con su acción y su motivo.
            var noAplicadas = new Dictionary<int, (AccionImportacionItem Accion, string Mensaje)>();

            var aplicada = false;
            string? falla = null;
            await using (var tx = await _db.Database.BeginTransactionAsync(sinCorte))
            {
                try
                {
                    // Una sola vez: un segundo «Aplicar» espera el bloqueo de esta fila y después la encuentra usada.
                    if (await TomarLoteAsync(loteId, EstadoImportacionLote.Simulado, sinCorte) == 0)
                        return (null, PrecioService.MensajePlanillaYaUsada);

                    // 1. Las modificaciones, con la versión y las validaciones de ahora. No se revalidan una por una: Calidad de datos
                    // junta lo guardado en la transacción y lo revalida una vez al confirmarla (o nada, si se revierte).
                    var ctx = new ContextoCorreccion();
                    await plantilla.CargarContextoAsync(_db, ctx, sinCorte);
                    var permisosCambio = new PermisosCorreccion(EditarEntidad: true, CambiarImportes: false);
                    // Una fila encontrada por su clave (sin Id) tiene que seguir encontrando el mismo registro: la huella no incluye el
                    // código ni el documento, y si alguien se lo cambió (o se lo dio a otro) la fila escribiría sobre el que ya no es.
                    var indice = PlanillaUnica.Columnas(entidad).Select((c, i) => (c.Clave, i)).ToDictionary(p => p.Clave, p => p.i, StringComparer.Ordinal);
                    var clavesAhora = modifican.Any(i => PorClave(detalles[i.Id])) ? await ClavesExistentesAsync(entidad, sinCorte) : null;
                    foreach (var item in modifican)
                    {
                        if (clavesAhora != null && PorClave(detalles[item.Id]))
                        {
                            var celdas = Rellenar(detalles[item.Id].Celdas, cantidad);
                            if (ClaveDeFila(entidad, clave => celdas[indice[clave]]) is not { } claveFila
                                || !clavesAhora.TryGetValue(claveFila, out var idAhora) || idAhora != item.EntidadId)
                            {
                                noAplicadas[item.Id] = (AccionImportacionItem.ConflictoVersion, MotivoNoAplicada(AccionImportacionItem.ConflictoVersion, null, detalles[item.Id]));
                                continue;
                            }
                        }
                        var (accion, mensaje) = await AplicarFilaAsync(plantilla, campos, ctx, item, permisosCambio, sinCorte);
                        _db.ChangeTracker.Clear();
                        if (accion != AccionImportacionItem.Modificar)
                            noAplicadas[item.Id] = (accion, MotivoNoAplicada(accion, mensaje, detalles[item.Id]));
                    }

                    // 2. Las altas, leídas otra vez con los datos de ahora. Una cuya clave ahora existe no pasa a modificar (§1.9).
                    var refs = await ReferenciasAltaAsync(entidad, sinCorte);
                    InterpretarFilasAlta(entidad, altas, refs, OpcionesAlta.Unica(entidad));
                    if (altas.Count > 0)
                    {
                        var existentes = await ClavesExistentesAsync(entidad, sinCorte);
                        foreach (var alta in altas.Where(a => a.Errores.Count == 0 && a.ClaveUnica != null && existentes.ContainsKey(a.ClaveUnica)))
                        {
                            alta.Errores.Add(new ErrorAlta(ColumnaClave(entidad), MensajeCambioDesdeVistaPrevia));
                            alta.Accion = AccionImportacionItem.Conflicto;
                        }
                    }
                    if (noAplicadas.Count == 0 && altas.All(f => f.Errores.Count == 0))
                        await CrearFilasAltaAsync(entidad, altas, refs, Usuario(usuario), sinCorte, MensajeCambioDesdeVistaPrevia);

                    if (noAplicadas.Count == 0 && altas.All(f => f.Errores.Count == 0 && f.Accion == AccionImportacionItem.Crear))
                    {
                        await CerrarUnicaAsync(loteId, altas, sinCorte);
                        await tx.CommitAsync(sinCorte);
                        aplicada = true;
                    }
                    else
                        await tx.RollbackAsync(sinCorte);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "La planilla única {LoteId} no se pudo aplicar", loteId);
                    falla = MensajeUnicaFallida;
                    // Lo guardado antes de la falla se revierte con la transacción: Calidad de datos no lo revalida.
                    _db.DescartarCalidadTrasConfirmar();
                }
                finally
                {
                    _db.ChangeTracker.Clear();
                }
            }

            if (falla != null)
                return (null, falla);
            if (!aplicada)
            {
                // Revertido todo, la planilla sigue sin aplicar: cada fila dice qué cambió y «Aplicar» queda frenado hasta subirla de nuevo.
                var rechazadasAhora = await GuardarFilasUnicaAsync(entidad, loteId, altas, noAplicadas, sinCorte);
                return (null, $"Desde la vista previa cambió algo: {(rechazadasAhora == 1 ? "una fila ya no se puede aplicar" : $"{rechazadasAhora:N0} filas ya no se pueden aplicar")}. "
                              + "No se aplicó nada: abajo está el motivo de cada una.");
            }

            var aplicado = await _db.ImportacionLotes.AsNoTracking().FirstAsync(l => l.Id == loteId, sinCorte);
            await _auditoria.RegistrarEventoAsync(PlanillasUi.ModuloDe(entidad), "importar", entidad.ToString(),
                $"Aplicó la planilla {loteId} («Subir planilla»): {CalidadDatosUi.Cantidad(entidad, aplicado.Creados)} "
                + $"{CalidadDatosUi.Concordar(entidad, aplicado.Creados == 1 ? "creado" : "creados", aplicado.Creados == 1 ? "creada" : "creadas")}, "
                + $"{CalidadDatosUi.Cantidad(entidad, aplicado.Modificados)} con cambios y {aplicado.SinCambios:N0} sin cambios.");
            return (aplicado, null);
        }

        /// <summary>Por qué una modificación ya no se aplica, dicho para quien subió la planilla.</summary>
        /// <summary>La fila se encontró por su clave (sin Id): su primera celda, la del Id, está vacía.</summary>
        private static bool PorClave(DetalleFilaUnica detalle) => detalle.Celdas.Length == 0 || detalle.Celdas[0].Length == 0;

        private static string MotivoNoAplicada(AccionImportacionItem accion, string? mensaje, DetalleFilaUnica detalle)
        {
            // Encontrada por su clave (sin Id), la fila se compara con lo de hoy al subirla de nuevo; con Id, hay que bajarla otra vez.
            return accion switch
            {
                AccionImportacionItem.ConflictoVersion => PorClave(detalle)
                    ? "Cambió desde la vista previa: subila de nuevo."
                    : "Se modificó después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.",
                _ => mensaje ?? "No se pudo guardar este registro.",
            };
        }

        /// <summary>Aplicada: cada fila queda aplicada (las que crean, con el Id creado) y el lote, con sus conteos.</summary>
        private async Task CerrarUnicaAsync(int loteId, IReadOnlyList<FilaAlta> altas, CancellationToken ct)
        {
            await _db.ImportacionLoteItems
                .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Aplicado, true), ct);
            if (altas.Count > 0)
            {
                var porItem = altas.ToDictionary(f => f.ItemId);
                foreach (var item in await _db.ImportacionLoteItems
                             .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Crear).ToListAsync(ct))
                {
                    item.EntidadId = porItem[item.Id].EntidadId;
                    item.Aplicado = true;
                }
            }
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, ct);
            Contar(lote, await _db.ImportacionLoteItems.AsNoTracking().Where(i => i.ImportacionLoteId == loteId).ToListAsync(ct));
            lote.Estado = EstadoImportacionLote.Aplicado;
            lote.Fin = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        /// <summary>
        /// Al aplicar, lo que cambió desde la vista previa queda en cada fila (fuera de la transacción revertida) y el lote, con sus
        /// conteos nuevos, sigue sin aplicar. Devuelve cuántas filas quedaron rechazadas.
        /// </summary>
        private async Task<int> GuardarFilasUnicaAsync(
            EntidadMaestra entidad, int loteId, IReadOnlyList<FilaAlta> altas,
            IReadOnlyDictionary<int, (AccionImportacionItem Accion, string Mensaje)> noAplicadas, CancellationToken ct)
        {
            var porItem = altas.ToDictionary(f => f.ItemId);
            var items = await _db.ImportacionLoteItems.Where(i => i.ImportacionLoteId == loteId).ToListAsync(ct);
            foreach (var item in items)
            {
                if (porItem.TryGetValue(item.Id, out var alta))
                {
                    // Una fila que crea y no tiene problemas, pero no se llegó a crear porque otra fila ya frenaba la planilla, sigue
                    // para crear: no es una de las que «ya no se pueden aplicar».
                    item.Accion = alta.Errores.Count == 0 && alta.Accion == null ? AccionImportacionItem.Crear : AccionAlta(alta);
                    item.Mensaje = Mensaje(alta.Errores.Concat(alta.Avisos).Select(e => e.Texto));
                    item.CambiosJson = JsonSerializer.Serialize(DetalleDeAlta(alta), Json);
                }
                else if (noAplicadas.TryGetValue(item.Id, out var motivo))
                {
                    var detalle = DetalleUnica(item);
                    item.Accion = motivo.Accion;
                    item.Mensaje = Recortar(motivo.Mensaje, LargoMensaje);
                    item.CambiosJson = JsonSerializer.Serialize(detalle with { Errores = [new ErrorAlta(null, motivo.Mensaje)] }, Json);
                }
            }
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, ct);
            Contar(lote, items);
            await _db.SaveChangesAsync(ct);
            _db.ChangeTracker.Clear();
            return items.Count(i => EsRechazada(i.Accion));
        }

        // ---- Deshacer -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// §1.10: deshace una planilla única aplicada, todo junto o nada. Lo impide un registro creado que ya se usó (como en el deshacer
        /// de altas, <see cref="UsosAsync"/>) o uno modificado que cambió después (como en el de «Cambiar datos»): entonces no cambia nada y
        /// guarda cuáles lo impiden. Si no, en una transacción, primero vuelve las filas que modificaron a sus datos de antes (un valor
        /// provisional de antes vuelve tal cual) y después da de baja lo creado (las subcategorías antes que sus principales). Calidad de
        /// datos revalida todo al confirmar: lo dado de baja deja de estar pendiente y lo vuelto atrás, con sus inconsistencias de antes.
        /// Solo quien la subió; pide el «Eliminar» del maestro si creó algo y su edición si cambió algo.
        /// </summary>
        public async Task<(bool Exitoso, string Mensaje)> DeshacerUnicaAsync(
            int loteId, string? usuario, PermisosDeshacerUnica permisos, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(TipoImportacionLote.Planilla, loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (false, "No se encontró la planilla.");
            if (lote.Estado == EstadoImportacionLote.Deshecho)
                return (false, "Esta planilla ya se deshizo.");
            if (lote.Estado != EstadoImportacionLote.Aplicado)
                return (false, "Esta planilla no se aplicó: no hay nada para deshacer.");

            var aplicadas = (await ItemsAsync(loteId, ct)).Where(i => i.Aplicado && i.EntidadId != null).ToList();
            var filaDe = FilasDeCreados(aplicadas.Where(i => i.Accion == AccionImportacionItem.Crear));
            var modificadas = aplicadas.Where(i => i.Accion == AccionImportacionItem.Modificar)
                .Select(i => new FilaAVolver(i.Fila ?? 0, i.EntidadId!.Value, Detalle(i).Cambios))
                .Where(f => f.Cambios.Count > 0)
                .ToList();
            if (filaDe.Count == 0 && modificadas.Count == 0)
                return (false, "La planilla no creó ni cambió nada: no hay nada para deshacer.");
            var plural = PluralMinuscula(entidad);
            if (filaDe.Count > 0 && !permisos.Eliminar)
                return (false, $"Tu rol no permite dar de baja {plural}: deshacer esta planilla da de baja lo que creó.");
            if (modificadas.Count > 0 && !permisos.Editar)
                return (false, $"Tu rol no permite editar {plural}: deshacer esta planilla vuelve a sus datos de antes lo que cambió.");

            var plantilla = PlantillaCorreccion.De(entidad);
            var porClave = PerfilPlanilla.Unica.Campos(entidad).ToDictionary(c => c.Clave);
            var (fin, bloqueos) = await DeshacerEnTransaccionAsync(loteId, lote.Tipo,
                async c =>
                [
                    .. await BloqueosDeCreadosAsync(entidad, filaDe, c),
                    .. await BloqueosDeModificacionesAsync(plantilla, porClave, modificadas, c),
                ],
                [
                    c => VolverModificacionesAsync(plantilla, porClave, modificadas, provisionales: true, c),
                    c => DarDeBajaCreadosAsync(entidad, filaDe, c),
                ]);
            switch (fin)
            {
                case FinDeshacer.YaTomada:
                    return (false, MensajeDeshaciendose);
                case FinDeshacer.Fallida:
                    return (false, "No se pudo deshacer la planilla y no se cambió nada. Intentá de nuevo en unos minutos.");
                case FinDeshacer.Bloqueada:
                    return (false, $"No se deshizo: {(bloqueos.Count == 1 ? "una fila no se puede deshacer" : $"{bloqueos.Count:N0} filas no se pueden deshacer")} "
                                   + "y la planilla se deshace toda junta o nada. No se cambió ni se dio de baja nada: abajo están cuáles lo impiden "
                                   + "(lo que ya se usó se da de baja desde su pantalla).");
            }

            var resumen = ResumenDeshecha(entidad, filaDe.Count, modificadas.Count);
            await _auditoria.RegistrarEventoAsync(PlanillasUi.ModuloDe(entidad), "importar", entidad.ToString(),
                $"Deshizo la planilla {loteId} («Subir planilla»): {resumen}.");
            return (true, $"Se deshizo la planilla: {resumen}.");
        }

        /// <summary>«2 clientes dados de baja y 1 cliente vuelto a sus datos de antes» (sin la parte que no hubo).</summary>
        private static string ResumenDeshecha(EntidadMaestra entidad, int dadosDeBaja, int vueltos)
        {
            var partes = new List<string>(2);
            if (dadosDeBaja > 0)
                partes.Add($"{CalidadDatosUi.Cantidad(entidad, dadosDeBaja)} "
                           + CalidadDatosUi.Concordar(entidad, dadosDeBaja == 1 ? "dado" : "dados", dadosDeBaja == 1 ? "dada" : "dadas") + " de baja");
            if (vueltos > 0)
                partes.Add($"{CalidadDatosUi.Cantidad(entidad, vueltos)} "
                           + CalidadDatosUi.Concordar(entidad, vueltos == 1 ? "vuelto" : "vueltos", vueltos == 1 ? "vuelta" : "vueltas") + " a sus datos de antes");
            return string.Join(" y ", partes);
        }
    }
}
