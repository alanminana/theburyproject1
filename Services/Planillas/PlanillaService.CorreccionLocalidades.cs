using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Geografia;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>Un cambio repetido de la corrección automática: «SAN MIGUEL DEL MONTE» → «San Miguel del Monte», en tantos clientes.</summary>
    public sealed record GrupoCorreccionLocalidad(string Campo, string Antes, string Despues, int Cantidad);

    /// <summary>Lo que muestra la vista previa de la corrección automática. Son nombres de lugar: no lleva datos personales.</summary>
    public sealed record ResumenCorreccionLocalidades(
        IReadOnlyList<GrupoCorreccionLocalidad> Grupos,
        int OtrosGrupos,
        IReadOnlyDictionary<string, int> ParaRevisar,
        int Pendientes)
    {
        public int TotalParaRevisar => ParaRevisar.Values.Sum();
    }

    public sealed partial class PlanillaService
    {
        /// <summary><see cref="ImportacionLote.SistemaOrigen"/> de la corrección automática con la lista oficial.</summary>
        public const string OrigenCorreccionLocalidades = "localidades-oficiales";

        private const int GruposEnResumen = 40;

        /// <summary>
        /// Corrección automática de clientes con la lista oficial (Q-44). Propone solo lo seguro: una localidad que difiere del
        /// nombre oficial en mayúsculas, tildes, signos o abreviaturas; una provincia escrita con otro nombre («CABA»); y la
        /// provincia que falta cuando la localidad está en una sola. Lo demás (un partido en lugar de la localidad, otra
        /// provincia, un nombre que no figura) queda para revisar a mano. Arma una vista previa de Calidad de datos: no cambia
        /// ningún cliente hasta que se aplica.
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararCorreccionLocalidadesAsync(
            string? usuario, PermisosCorreccion permisos, CancellationToken ct = default)
        {
            const EntidadMaestra entidad = EntidadMaestra.Cliente;
            if (!permisos.EditarEntidad)
                return (null, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");

            var catalogo = await CatalogoGeograficoCache.ObtenerAsync(_db, ct);
            if (!catalogo.TieneLocalidades)
                return (null, "Todavía no se descargó la lista oficial de localidades. Usá «Actualizar la lista» y volvé a probar.");

            var perfil = PerfilPlanilla.Calidad;
            var plantilla = PlantillaCorreccion.De(entidad);
            var campos = perfil.Campos(entidad);
            var porClave = campos.ToDictionary(c => c.Clave);
            var ctx = new ContextoCorreccion();
            await plantilla.CargarContextoAsync(_db, ctx, ct);

            var ids = await _db.Clientes.AsNoTracking().Where(c => !c.IsDeleted).OrderBy(c => c.Id).Select(c => c.Id).ToListAsync(ct);
            var filas = new List<FilaLeida>();
            var actuales = new Dictionary<int, RegistroCorregible>();
            var paraRevisar = new Dictionary<string, int>(StringComparer.Ordinal);
            var pendientes = 0;
            foreach (var tanda in ids.Chunk(LoteCarga))
            {
                foreach (var (id, actual) in (await plantilla.CargarAsync(_db, tanda, ct)).OrderBy(p => p.Key))
                {
                    var cliente = (Cliente)actual.Entidad;
                    var identificacion = catalogo.Identificar(cliente.Localidad, cliente.Provincia);
                    var cambios = CambiosUbicacion(actual, identificacion, porClave, plantilla, ctx);
                    // También cuenta el que solo recibe la provincia oficial («Capital Federal») con una localidad que no coincide.
                    if (MotivoRevision(identificacion) is { } motivo)
                        paraRevisar[motivo] = paraRevisar.GetValueOrDefault(motivo) + 1;
                    if (cambios.Count == 0)
                        continue;
                    if (filas.Count == MaximoFilas)
                    {
                        pendientes++;
                        continue;
                    }

                    var fila = new FilaLeida { Numero = filas.Count + 1, Celdas = [], Id = id, Version = Huella(campos, actual), Nombre = actual.Nombre };
                    fila.Cambios.AddRange(cambios);
                    filas.Add(fila);
                    actuales[id] = actual;
                }
            }

            if (filas.Count == 0)
                return (null, paraRevisar.Count == 0
                    ? "No hay localidades para corregir: todas están escritas como en la lista oficial."
                    : $"No hay localidades para corregir automáticamente. Quedan {paraRevisar.Values.Sum():N0} para revisar a mano en Calidad de datos.");

            var grupos = filas.SelectMany(f => f.Cambios)
                .GroupBy(c => (c.Encabezado, c.Antes, c.Despues))
                .Select(g => new GrupoCorreccionLocalidad(g.Key.Encabezado, g.Key.Antes, g.Key.Despues, g.Count()))
                .OrderByDescending(g => g.Cantidad).ThenBy(g => g.Campo, StringComparer.Ordinal).ThenBy(g => g.Antes, StringComparer.Ordinal)
                .ToList();

            // PreverAsync aplica los cambios en memoria sobre las entidades leídas sin seguimiento: va al final.
            await PreverAsync(perfil, entidad, plantilla, ctx, actuales, filas, ct);

            var items = filas.Select(fila => new ImportacionLoteItem
            {
                Fila = fila.Numero,
                EntidadTipo = entidad,
                EntidadId = fila.Id,
                Accion = AccionImportacionItem.Modificar,
                CambiosJson = JsonSerializer.Serialize(
                    new DetalleFilaCorreccion(fila.Nombre ?? string.Empty, fila.Cambios, fila.Resuelve, fila.Aparece), Json),
                VersionEsperada = fila.Version,
            }).ToList();

            var resumen = new ResumenCorreccionLocalidades(
                grupos.Take(GruposEnResumen).ToList(), Math.Max(0, grupos.Count - GruposEnResumen), paraRevisar, pendientes);
            var ahora = DateTime.UtcNow;
            var lote = new ImportacionLote
            {
                Tipo = perfil.TipoLote,
                Estado = EstadoImportacionLote.Simulado,
                Entidad = entidad,
                SistemaOrigen = OrigenCorreccionLocalidades,
                Usuario = usuario,
                Inicio = ahora,
                Fin = ahora,
                TotalFilas = items.Count,
                Modificados = items.Count,
                Resumen = JsonSerializer.Serialize(resumen, Json),
                Items = items,
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de la corrección de localidades {LoteId}: {Filas} clientes a corregir, {Revisar} para revisar a mano, {Pendientes} para una próxima vuelta",
                lote.Id, items.Count, resumen.TotalParaRevisar, pendientes);
            return (lote.Id, null);
        }

        /// <summary>Quien firma la corrección que hace sola la tarea de fondo.</summary>
        public const string UsuarioCorreccionAutomatica = "Sistema";

        /// <summary>
        /// Corrección sin vista previa (Q-44, decisión del propietario del 2026-12-28): aplica los mismos cambios seguros que el
        /// botón, para que una importación o un dato escrito a mano queden con el nombre oficial sin depender de nadie, en el
        /// orden que sea. Lo dudoso sigue para revisar a mano. La llama la tarea de fondo de la lista oficial. Devuelve el lote
        /// aplicado, o null si no había nada seguro para corregir (en ese caso no guarda nada).
        /// </summary>
        public async Task<ImportacionLote?> CorregirLocalidadesAutomaticamenteAsync(CancellationToken ct = default)
        {
            var catalogo = await CatalogoGeograficoCache.ObtenerAsync(_db, ct);
            if (!catalogo.TieneLocalidades)
                return null;
            // Previa barata, por combinación distinta: sin ningún cambio seguro no se lee cada cliente ni se arma un lote.
            var pares = await _db.Clientes.AsNoTracking().Where(c => !c.IsDeleted)
                .Select(c => new { c.Localidad, c.Provincia }).Distinct().ToListAsync(ct);
            if (!pares.Any(p => TieneCambioSeguro(catalogo.Identificar(p.Localidad, p.Provincia), p.Localidad, p.Provincia)))
                return null;

            var permisos = new PermisosCorreccion(EditarEntidad: true, CambiarImportes: false);
            var (loteId, motivo) = await PrepararCorreccionLocalidadesAsync(UsuarioCorreccionAutomatica, permisos, ct);
            if (loteId is not { } id)
            {
                _logger.LogInformation("Corrección automática de localidades sin cambios: {Motivo}", motivo);
                return null;
            }
            var (lote, error) = await AplicarAsync(PerfilPlanilla.Calidad, id, UsuarioCorreccionAutomatica, permisos, ct);
            if (lote == null)
                _logger.LogWarning("La corrección automática de localidades {LoteId} no se aplicó: {Error}", id, error);
            return lote;
        }

        /// <summary>Lo mismo que <see cref="CambiosUbicacion"/> decide cambiar, sin leer el cliente.</summary>
        private static bool TieneCambioSeguro(IdentificacionLocalidad identificacion, string? localidad, string? provincia)
        {
            var nuevaLocalidad = identificacion.Clasificacion is ClasificacionLocalidad.Escritura or ClasificacionLocalidad.CompletarProvincia
                ? identificacion.Localidad
                : null;
            return (!string.IsNullOrEmpty(nuevaLocalidad) && !string.Equals(nuevaLocalidad, localidad, StringComparison.Ordinal))
                || (!string.IsNullOrEmpty(identificacion.Provincia) && !string.Equals(identificacion.Provincia, provincia, StringComparison.Ordinal));
        }

        /// <summary>El resumen de una corrección automática, o null si el lote es de una planilla subida.</summary>
        public static ResumenCorreccionLocalidades? LeerResumenCorreccionLocalidades(ImportacionLote lote)
        {
            if (lote.SistemaOrigen != OrigenCorreccionLocalidades || string.IsNullOrEmpty(lote.Resumen))
                return null;
            try
            {
                return JsonSerializer.Deserialize<ResumenCorreccionLocalidades>(lote.Resumen, Json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Los cambios seguros de un cliente. Cada valor nuevo pasa por la misma lectura que una celda de la planilla: si no la
        /// pasara, el cliente queda como está.
        /// </summary>
        private static List<CambioCampo> CambiosUbicacion(
            RegistroCorregible actual, IdentificacionLocalidad identificacion, IReadOnlyDictionary<string, CampoCorreccion> campos,
            PlantillaCorreccion plantilla, ContextoCorreccion ctx)
        {
            var cambios = new List<CambioCampo>();
            var localidad = identificacion.Clasificacion is ClasificacionLocalidad.Escritura or ClasificacionLocalidad.CompletarProvincia
                ? identificacion.Localidad
                : null;
            Agregar("Localidad", localidad);
            // La provincia oficial: la que corresponde a lo escrito («CABA») o la que falta (localidad en una sola provincia).
            Agregar("Provincia", identificacion.Provincia);
            return cambios;

            void Agregar(string clave, string? nuevo)
            {
                var antes = actual.Valores[clave];
                if (string.IsNullOrEmpty(nuevo) || string.Equals(antes, nuevo, StringComparison.Ordinal))
                    return;
                var campo = campos[clave];
                var leido = plantilla.Interpretar(campo, nuevo, actual, ctx);
                if (leido.Error == null && leido.Valor != null && !plantilla.Igual(campo, leido.Valor, antes))
                    cambios.Add(new CambioCampo(campo.Clave, campo.Encabezado, antes, leido.Valor));
            }
        }

        private static string? MotivoRevision(IdentificacionLocalidad identificacion) => identificacion.Clasificacion switch
        {
            ClasificacionLocalidad.Partido => "Escriben un partido o departamento en lugar de la localidad",
            ClasificacionLocalidad.OtraProvincia => "La localidad figura en otra provincia",
            ClasificacionLocalidad.SinCoincidencia => "La localidad no figura en la lista oficial",
            ClasificacionLocalidad.Ambigua => "Coincide con más de una localidad: hay que elegirla en el buscador",
            _ => null
        };
    }
}
