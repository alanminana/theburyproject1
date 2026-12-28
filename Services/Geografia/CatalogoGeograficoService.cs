using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Geografia
{
    public sealed record ResultadoDescargaCatalogo(bool Exitoso, ResultadoActualizacionCatalogo Resultado, string Mensaje);

    /// <summary>La última corrección que hizo sola la tarea de fondo: cuándo terminó y cuántos clientes cambió.</summary>
    public sealed record CorreccionAutomaticaLocalidades(DateTime FinUtc, int Clientes);

    public interface ICatalogoGeograficoService
    {
        Task<CatalogoGeografico> ObtenerCatalogoAsync(CancellationToken cancellationToken = default);

        Task<IReadOnlyList<LocalidadSugerida>> BuscarAsync(string? texto, string? provincia, int cantidad, CancellationToken cancellationToken = default);

        Task<CatalogoGeograficoEstado> ObtenerEstadoAsync(CancellationToken cancellationToken = default);

        /// <summary>La última corrección automática de localidades que cambió algún cliente, o null si nunca hubo.</summary>
        Task<CorreccionAutomaticaLocalidades?> ObtenerUltimaCorreccionAutomaticaAsync(CancellationToken cancellationToken = default);

        /// <summary>Descarga la lista oficial y la guarda si cambió. Una respuesta incompleta o fallida conserva lo anterior.</summary>
        Task<ResultadoDescargaCatalogo> ActualizarAsync(
            DisparadorActualizacionCatalogo disparador, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Lo que llama la tarea programada: decide con lo guardado si toca descargar.</summary>
        Task ActualizarSiCorrespondeAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>Candado del proceso (singleton): una sola descarga a la vez, sea programada o pedida por un usuario.</summary>
    public sealed class CatalogoGeograficoCandado
    {
        private readonly SemaphoreSlim _descarga = new(1, 1);

        public bool IntentarTomar() => _descarga.Wait(0);

        public void Liberar() => _descarga.Release();
    }

    /// <summary>
    /// Lista oficial de provincias y localidades (Georef). Se descarga sola cada 30 días y se puede pedir a mano. Los
    /// clientes, proveedores y envíos guardan los nombres como texto: la lista solo sugiere y compara.
    /// </summary>
    public sealed class CatalogoGeograficoService : ICatalogoGeograficoService
    {
        public const int MinimoProvincias = 20;
        public const int MinimoLocalidades = 3000;
        public static readonly TimeSpan Vigencia = TimeSpan.FromDays(30);
        public static readonly TimeSpan EsperaTrasError = TimeSpan.FromHours(6);
        public static readonly TimeSpan EsperaEntreIntentos = TimeSpan.FromHours(1);
        private const int TamanoTanda = 500;

        private readonly AppDbContext _context;
        private readonly IGeorefCliente _georef;
        private readonly IRelojComercial _reloj;
        private readonly CatalogoGeograficoCandado _candado;
        private readonly ILogger<CatalogoGeograficoService> _logger;

        public CatalogoGeograficoService(
            AppDbContext context,
            IGeorefCliente georef,
            IRelojComercial reloj,
            CatalogoGeograficoCandado candado,
            ILogger<CatalogoGeograficoService> logger)
        {
            _context = context;
            _georef = georef;
            _reloj = reloj;
            _candado = candado;
            _logger = logger;
        }

        public Task<CatalogoGeografico> ObtenerCatalogoAsync(CancellationToken cancellationToken = default)
            => CatalogoGeograficoCache.ObtenerAsync(_context, cancellationToken);

        public async Task<IReadOnlyList<LocalidadSugerida>> BuscarAsync(
            string? texto, string? provincia, int cantidad, CancellationToken cancellationToken = default)
            => (await ObtenerCatalogoAsync(cancellationToken)).Buscar(texto, provincia, cantidad);

        public async Task<CatalogoGeograficoEstado> ObtenerEstadoAsync(CancellationToken cancellationToken = default)
            => await _context.CatalogoGeograficoEstado.AsNoTracking()
                   .FirstOrDefaultAsync(e => e.Id == CatalogoGeograficoEstado.IdUnico, cancellationToken)
               ?? new CatalogoGeograficoEstado();

        public async Task<CorreccionAutomaticaLocalidades?> ObtenerUltimaCorreccionAutomaticaAsync(CancellationToken cancellationToken = default)
            => await _context.ImportacionLotes.AsNoTracking()
                .Where(l => l.SistemaOrigen == Planillas.PlanillaService.OrigenCorreccionLocalidades
                            && l.Usuario == Planillas.PlanillaService.UsuarioCorreccionAutomatica
                            && l.Estado == EstadoImportacionLote.Aplicado && l.Modificados > 0 && l.Fin != null)
                .OrderByDescending(l => l.Fin)
                .Select(l => new CorreccionAutomaticaLocalidades(l.Fin!.Value, l.Modificados))
                .FirstOrDefaultAsync(cancellationToken);

        public async Task ActualizarSiCorrespondeAsync(CancellationToken cancellationToken = default)
        {
            var estado = await ObtenerEstadoAsync(cancellationToken);
            if (!CorrespondeDescargar(estado, _reloj.AhoraUtc))
                return;

            var resultado = await ActualizarAsync(DisparadorActualizacionCatalogo.Programada, "Sistema", cancellationToken);
            if (!resultado.Exitoso)
                _logger.LogWarning("No se pudo actualizar la lista oficial de localidades: {Mensaje}", resultado.Mensaje);
        }

        /// <summary>
        /// Tras una falla espera <see cref="EsperaTrasError"/>; sin lista, descarga; con lista, cuando venció la
        /// <see cref="Vigencia"/>. Nunca dos intentos dentro de <see cref="EsperaEntreIntentos"/>.
        /// </summary>
        public static bool CorrespondeDescargar(CatalogoGeograficoEstado estado, DateTime ahoraUtc)
        {
            if (estado.UltimoIntentoUtc is { } intento)
            {
                if (estado.UltimoResultado == ResultadoActualizacionCatalogo.Error && ahoraUtc - intento < EsperaTrasError)
                    return false;
                if (ahoraUtc - intento < EsperaEntreIntentos)
                    return false;
            }

            return estado.UltimaActualizacionUtc is not { } actualizada || ahoraUtc - actualizada >= Vigencia;
        }

        public async Task<ResultadoDescargaCatalogo> ActualizarAsync(
            DisparadorActualizacionCatalogo disparador, string usuario, CancellationToken cancellationToken = default)
        {
            if (!_candado.IntentarTomar())
                return new(false, ResultadoActualizacionCatalogo.Ninguno, "Ya hay una actualización de la lista en curso.");

            try
            {
                var ahora = _reloj.AhoraUtc;
                DescargaGeoref descarga;
                try
                {
                    descarga = await _georef.DescargarAsync(cancellationToken);
                }
                catch (GeorefException ex)
                {
                    return await RegistrarErrorAsync(ahora, ex.Message, cancellationToken);
                }

                var problema = Validar(descarga);
                if (problema != null)
                    return await RegistrarErrorAsync(ahora, problema, cancellationToken);

                var huella = CalcularHuella(descarga);
                var estado = await ObtenerEstadoParaEscribirAsync(cancellationToken);
                if (estado.Huella == huella && estado.Revision != null)
                {
                    estado.UltimoIntentoUtc = ahora;
                    estado.UltimaActualizacionUtc = ahora;
                    estado.UltimoResultado = ResultadoActualizacionCatalogo.SinCambios;
                    estado.UltimoMensaje = $"La lista oficial no cambió ({estado.CantidadLocalidades:N0} localidades).";
                    await _context.SaveChangesAsync(cancellationToken);
                    return new(true, ResultadoActualizacionCatalogo.SinCambios, estado.UltimoMensaje);
                }

                try
                {
                    await ReemplazarAsync(descarga, huella, ahora, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // La transacción se revirtió: queda la lista anterior.
                    _logger.LogError(ex, "No se pudo guardar la lista oficial de localidades");
                    return await RegistrarErrorAsync(ahora, "No se pudo guardar la lista descargada. Se conserva la anterior.", cancellationToken);
                }

                var mensaje = $"Lista oficial actualizada: {descarga.Provincias.Count} provincias y {descarga.Localidades.Count:N0} localidades.";
                _logger.LogInformation("{Mensaje} Pedido por {Usuario} ({Disparador}).", mensaje, usuario, disparador);
                return new(true, ResultadoActualizacionCatalogo.Correcto, mensaje);
            }
            finally
            {
                _candado.Liberar();
            }
        }

        private async Task ReemplazarAsync(DescargaGeoref descarga, string huella, DateTime ahora, CancellationToken cancellationToken)
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);

            var provincias = await _context.ProvinciasOficiales.ToDictionaryAsync(p => p.Id, cancellationToken);
            foreach (var provincia in descarga.Provincias)
            {
                if (provincias.TryGetValue(provincia.Id, out var existente))
                    existente.Nombre = provincia.Nombre;
                else
                    _context.ProvinciasOficiales.Add(new ProvinciaOficial { Id = provincia.Id, Nombre = provincia.Nombre });
            }
            await _context.SaveChangesAsync(cancellationToken);

            await _context.LocalidadesOficiales.ExecuteDeleteAsync(cancellationToken);
            foreach (var tanda in descarga.Localidades.Chunk(TamanoTanda))
            {
                _context.LocalidadesOficiales.AddRange(tanda.Select(l => new LocalidadOficial
                {
                    Id = l.Id,
                    ProvinciaId = l.ProvinciaId,
                    Nombre = l.Nombre,
                    Departamento = string.IsNullOrWhiteSpace(l.Departamento) ? null : l.Departamento,
                    Categoria = string.IsNullOrWhiteSpace(l.Categoria) ? null : l.Categoria
                }));
                await _context.SaveChangesAsync(cancellationToken);
                _context.ChangeTracker.Clear();
            }

            var estado = await ObtenerEstadoParaEscribirAsync(cancellationToken);
            estado.Revision = Guid.NewGuid();
            estado.Huella = huella;
            estado.CantidadLocalidades = descarga.Localidades.Count;
            estado.UltimaActualizacionUtc = ahora;
            estado.UltimoIntentoUtc = ahora;
            estado.UltimoResultado = ResultadoActualizacionCatalogo.Correcto;
            estado.UltimoMensaje = $"{descarga.Localidades.Count:N0} localidades.";
            await _context.SaveChangesAsync(cancellationToken);

            await transaccion.CommitAsync(cancellationToken);
            _context.ChangeTracker.Clear();
        }

        private async Task<ResultadoDescargaCatalogo> RegistrarErrorAsync(DateTime ahora, string mensaje, CancellationToken cancellationToken)
        {
            _context.ChangeTracker.Clear();
            var estado = await ObtenerEstadoParaEscribirAsync(cancellationToken);
            estado.UltimoIntentoUtc = ahora;
            estado.UltimoResultado = ResultadoActualizacionCatalogo.Error;
            estado.UltimoMensaje = mensaje.Length > 500 ? mensaje[..500] : mensaje;
            await _context.SaveChangesAsync(cancellationToken);
            return new(false, ResultadoActualizacionCatalogo.Error, estado.UltimoMensaje);
        }

        private async Task<CatalogoGeograficoEstado> ObtenerEstadoParaEscribirAsync(CancellationToken cancellationToken)
        {
            var estado = await _context.CatalogoGeograficoEstado
                .FirstOrDefaultAsync(e => e.Id == CatalogoGeograficoEstado.IdUnico, cancellationToken);
            if (estado == null)
            {
                estado = new CatalogoGeograficoEstado();
                _context.CatalogoGeograficoEstado.Add(estado);
            }
            return estado;
        }

        /// <summary>Una respuesta que no parece completa no reemplaza la lista guardada.</summary>
        internal static string? Validar(DescargaGeoref descarga)
        {
            if (descarga.Provincias.Count < MinimoProvincias)
                return $"La API devolvió {descarga.Provincias.Count} provincias: se esperaban al menos {MinimoProvincias}. Se conserva la lista anterior.";
            if (descarga.Localidades.Count < MinimoLocalidades)
                return $"La API devolvió {descarga.Localidades.Count:N0} localidades: se esperaban al menos {MinimoLocalidades:N0}. Se conserva la lista anterior.";

            var codigos = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in descarga.Provincias)
                if (p.Id.Length is < 1 or > 2 || p.Nombre.Length is < 1 or > 80 || !codigos.Add(p.Id))
                    return "La API devolvió una provincia incompleta o repetida. Se conserva la lista anterior.";

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in descarga.Localidades)
            {
                if (l.Id.Length is < 1 or > 12 || l.Nombre.Length is < 1 or > 100 || !codigos.Contains(l.ProvinciaId)
                    || l.Departamento?.Length > 80 || l.Categoria?.Length > 40 || !ids.Add(l.Id))
                    return "La API devolvió una localidad incompleta o repetida. Se conserva la lista anterior.";
            }
            return null;
        }

        internal static string CalcularHuella(DescargaGeoref descarga)
        {
            var texto = new StringBuilder();
            foreach (var p in descarga.Provincias.OrderBy(p => p.Id, StringComparer.Ordinal))
                texto.Append('P').Append(p.Id).Append('|').Append(p.Nombre).Append('\n');
            foreach (var l in descarga.Localidades.OrderBy(l => l.Id, StringComparer.Ordinal))
                texto.Append('L').Append(l.Id).Append('|').Append(l.ProvinciaId).Append('|').Append(l.Nombre)
                    .Append('|').Append(l.Departamento).Append('|').Append(l.Categoria).Append('\n');
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
        }
    }
}
