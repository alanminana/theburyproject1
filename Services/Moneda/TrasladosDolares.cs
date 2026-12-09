using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Pedido de envío de dólares billete a otra caja desde un turno abierto.</summary>
    public sealed record EnvioTrasladoDolares(int AperturaOrigenId, int CajaDestinoId, decimal MontoUsd, string Motivo, Guid IdempotencyKey);

    /// <summary>Traslado para mostrar en una caja (entrante o saliente).</summary>
    public sealed record TrasladoDolaresResumen(
        int Id,
        string CajaOrigen,
        string CajaDestino,
        decimal MontoUsd,
        string Motivo,
        EstadoTrasladoDolares Estado,
        string UsuarioEnvio,
        DateTime FechaEnvio,
        string? UsuarioResolucion,
        DateTime? FechaResolucion,
        string? MotivoAnulacion,
        bool Saliente);

    /// <summary>
    /// Fase 4.8: traslados de dólares billete entre cajas. Enviar, recibir y anular toman el MISMO lock de la apertura que el cierre y los movimientos
    /// (un cierre en curso los ve o los rechaza) y, para recibir o anular, además el lock de la fila del traslado, releída de la base bajo ese lock:
    /// una recepción y una anulación simultáneas no pueden resolver dos veces el mismo traslado.
    /// </summary>
    public interface ITrasladoDolaresService
    {
        Task<TrasladoDolares> EnviarAsync(EnvioTrasladoDolares pedido, string usuario, CancellationToken cancellationToken = default);

        /// <summary>Ingresa los dólares en el turno abierto <paramref name="aperturaDestinoId"/>, que tiene que ser de la caja destino.</summary>
        Task<TrasladoDolares> RecibirAsync(int trasladoId, int aperturaDestinoId, string usuario, CancellationToken cancellationToken = default);

        /// <summary>
        /// Devuelve los dólares al turno abierto actual de la caja de origen. Lo puede hacer quien envió o un supervisor
        /// (<paramref name="esSupervisor"/>, decidido por el controlador según el rol), aunque ya no esté en el padrón.
        /// </summary>
        Task<TrasladoDolares> AnularAsync(int trasladoId, string motivo, string usuario, bool esSupervisor, CancellationToken cancellationToken = default);

        /// <summary>Traslados en tránsito que salieron de la caja o que llegan a ella.</summary>
        Task<IReadOnlyList<TrasladoDolaresResumen>> ObtenerEnTransitoAsync(int cajaId, CancellationToken cancellationToken = default);

        /// <summary>Traslados enviados o recibidos en el turno (cualquier estado), para el detalle de la apertura.</summary>
        Task<IReadOnlyList<TrasladoDolaresResumen>> ObtenerDelTurnoAsync(int aperturaId, CancellationToken cancellationToken = default);

        /// <summary>Cajas activas a las que se puede enviar desde <paramref name="cajaOrigenId"/>.</summary>
        Task<IReadOnlyList<(int Id, string Nombre)>> ObtenerCajasDestinoAsync(int cajaOrigenId, CancellationToken cancellationToken = default);
    }

    public sealed class TrasladoDolaresService(
        AppDbContext context,
        ICompuertaDolarizacion compuerta,
        IRelojComercial reloj,
        ILogger<TrasladoDolaresService> logger,
        ISeguridadAuditoriaService? auditoria = null) : ITrasladoDolaresService
    {
        public const string ModuloAuditoria = "caja";
        public const string AccionEnvio = "TrasladoDolaresEnvio";
        public const string AccionRecepcion = "TrasladoDolaresRecepcion";
        public const string AccionAnulacion = "TrasladoDolaresAnulacion";

        public async Task<TrasladoDolares> EnviarAsync(EnvioTrasladoDolares pedido, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(pedido);
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            ExigirDisponible();
            if (pedido.IdempotencyKey == Guid.Empty)
                throw new InvalidOperationException("La clave de la operación no es válida. Recargá el formulario.");
            if (pedido.MontoUsd <= 0m || pedido.MontoUsd > CajaDolaresService.MaximoUsd || decimal.Round(pedido.MontoUsd, 2) != pedido.MontoUsd)
                throw new InvalidOperationException("Ingresá los dólares a trasladar: mayor a cero, con hasta dos decimales.");
            var motivo = ValidarMotivo(pedido.Motivo, "el motivo del traslado");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            await AperturaCajaConcurrencia.BloquearAsync(context, pedido.AperturaOrigenId, cancellationToken);

            var previo = await context.TrasladosDolares.AsNoTracking()
                .FirstOrDefaultAsync(t => t.IdempotencyKey == pedido.IdempotencyKey, cancellationToken);
            if (previo is not null)
            {
                if (previo.AperturaOrigenId != pedido.AperturaOrigenId || previo.CajaDestinoId != pedido.CajaDestinoId
                    || previo.MontoUsd != pedido.MontoUsd || previo.UsuarioEnvio != usuario)
                    throw new InvalidOperationException("La clave de la operación ya se usó con otros datos. Recargá el formulario.");
                return previo;
            }

            var apertura = await AbiertaAsync(pedido.AperturaOrigenId, "enviar dólares", cancellationToken);
            if (apertura.CajaId == pedido.CajaDestinoId)
                throw new InvalidOperationException("Elegí otra caja: el destino no puede ser la misma caja.");
            var destino = await context.Cajas.AsNoTracking()
                .Where(c => c.Id == pedido.CajaDestinoId && !c.IsDeleted && c.Activa)
                .Select(c => new { c.Id, c.Nombre })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("La caja destino no existe o no está activa.");
            var origen = await NombreCajaAsync(apertura.CajaId, cancellationToken);

            // Los dólares billete no pueden quedar en negativo.
            var saldo = (await CajaDolaresCalculo.CalcularAsync(context, pedido.AperturaOrigenId, cancellationToken)).Esperado;
            if (pedido.MontoUsd > saldo)
                throw new InvalidOperationException($"El traslado (US$ {pedido.MontoUsd:N2}) supera los dólares disponibles en la caja (US$ {saldo:N2}).");

            var ahora = DateTime.UtcNow;
            var salida = new MovimientoCajaDolares
            {
                AperturaCajaId = pedido.AperturaOrigenId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Egreso,
                Concepto = ConceptoMovimientoCaja.TrasladoEntreCajas,
                MontoUsd = pedido.MontoUsd,
                // Sin estado en el texto: el movimiento es histórico y el estado vigente del traslado se ve en el panel de tránsito.
                Descripcion = $"Traslado a {destino.Nombre}",
                Referencia = $"Traslado a {destino.Nombre}",
                Observaciones = motivo,
                Usuario = usuario,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(salida);
            await context.SaveChangesAsync(cancellationToken);

            var traslado = new TrasladoDolares
            {
                CajaOrigenId = apertura.CajaId,
                AperturaOrigenId = pedido.AperturaOrigenId,
                CajaDestinoId = destino.Id,
                MontoUsd = pedido.MontoUsd,
                Motivo = motivo,
                Estado = EstadoTrasladoDolares.EnTransito,
                UsuarioEnvio = usuario,
                FechaEnvio = ahora,
                MovimientoSalidaId = salida.Id,
                IdempotencyKey = pedido.IdempotencyKey,
                CreatedAt = ahora,
                CreatedBy = usuario
            };
            context.TrasladosDolares.Add(traslado);
            auditoria?.AgregarEvento(ModuloAuditoria, AccionEnvio, nameof(TrasladoDolares),
                $"US$ {pedido.MontoUsd:N2} de {origen} (turno {pedido.AperturaOrigenId}) a {destino.Nombre}. Motivo: {motivo}");
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Traslado de dólares {Id}: US$ {Monto:N2} de {Origen} a {Destino} por {Usuario}",
                traslado.Id, pedido.MontoUsd, origen, destino.Nombre, usuario);
            return traslado;
        }

        public async Task<TrasladoDolares> RecibirAsync(int trasladoId, int aperturaDestinoId, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            ExigirDisponible();

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            // Orden fijo de locks: la apertura (como el cierre) y después la fila del traslado.
            await AperturaCajaConcurrencia.BloquearAsync(context, aperturaDestinoId, cancellationToken);
            var traslado = await BloquearYLeerAsync(trasladoId, cancellationToken);

            if (traslado.Estado == EstadoTrasladoDolares.Recibido && traslado.AperturaResolucionId == aperturaDestinoId)
                return traslado;   // doble envío del mismo formulario: ya está recibido en este turno
            if (traslado.Estado != EstadoTrasladoDolares.EnTransito)
                throw new InvalidOperationException(traslado.Estado == EstadoTrasladoDolares.Anulado
                    ? "El traslado fue anulado: los dólares volvieron a la caja de origen."
                    : "El traslado ya fue recibido.");

            var apertura = await AbiertaAsync(aperturaDestinoId, "recibir dólares", cancellationToken);
            if (apertura.CajaId != traslado.CajaDestinoId)
                throw new InvalidOperationException("El traslado es para otra caja: lo recibe un turno de la caja destino.");
            var origen = await NombreCajaAsync(traslado.CajaOrigenId, cancellationToken);

            var ahora = DateTime.UtcNow;
            var entrada = new MovimientoCajaDolares
            {
                AperturaCajaId = aperturaDestinoId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Ingreso,
                Concepto = ConceptoMovimientoCaja.TrasladoEntreCajas,
                MontoUsd = traslado.MontoUsd,
                Descripcion = $"Traslado desde {origen}",
                Referencia = $"Traslado #{traslado.Id}",
                Observaciones = traslado.Motivo,
                Usuario = usuario,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(entrada);
            await context.SaveChangesAsync(cancellationToken);

            traslado.Estado = EstadoTrasladoDolares.Recibido;
            traslado.AperturaResolucionId = aperturaDestinoId;
            traslado.MovimientoResolucionId = entrada.Id;
            traslado.UsuarioResolucion = usuario;
            traslado.FechaResolucion = ahora;
            traslado.UpdatedAt = ahora;
            traslado.UpdatedBy = usuario;
            auditoria?.AgregarEvento(ModuloAuditoria, AccionRecepcion, nameof(TrasladoDolares),
                $"Traslado #{traslado.Id}: US$ {traslado.MontoUsd:N2} desde {origen}, recibido en el turno {aperturaDestinoId}.");
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Traslado de dólares {Id} recibido en el turno {Apertura} por {Usuario}", traslado.Id, aperturaDestinoId, usuario);
            return traslado;
        }

        public async Task<TrasladoDolares> AnularAsync(int trasladoId, string motivo, string usuario, bool esSupervisor, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(usuario);
            ExigirDisponible();
            var texto = ValidarMotivo(motivo, "el motivo de la anulación");

            // El reintegro va al turno abierto ACTUAL de la caja de origen (el del envío pudo haberse cerrado). Se resuelve fuera del lock y se
            // revalida adentro: si entre tanto se cerró, se rechaza.
            var cajaOrigen = await context.TrasladosDolares.AsNoTracking()
                .Where(t => t.Id == trasladoId)
                .Select(t => (int?)t.CajaOrigenId)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("El traslado no existe.");
            var aperturaReintegroId = await context.AperturasCaja.AsNoTracking()
                .Where(a => a.CajaId == cajaOrigen && !a.Cerrada && !a.IsDeleted)
                .OrderByDescending(a => a.Id)
                .Select(a => (int?)a.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException(
                    "La caja de origen no tiene un turno abierto para recibir el reintegro: abrila, o que la caja destino reciba el traslado.");

            var propia = context.Database.CurrentTransaction is null;
            await using var transaccion = propia ? await context.Database.BeginTransactionAsync(cancellationToken) : null;
            await AperturaCajaConcurrencia.BloquearAsync(context, aperturaReintegroId, cancellationToken);
            var traslado = await BloquearYLeerAsync(trasladoId, cancellationToken);

            if (traslado.Estado != EstadoTrasladoDolares.EnTransito)
                throw new InvalidOperationException(traslado.Estado == EstadoTrasladoDolares.Recibido
                    ? "El traslado ya fue recibido por la caja destino: no se puede anular."
                    : "El traslado ya estaba anulado.");
            if (!esSupervisor && !string.Equals(traslado.UsuarioEnvio, usuario, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Solo quien envió el traslado o un supervisor puede anularlo.");

            var apertura = await AbiertaAsync(aperturaReintegroId, "recibir el reintegro", cancellationToken);
            if (apertura.CajaId != traslado.CajaOrigenId)
                throw new InvalidOperationException("El reintegro va a la caja de origen del traslado.");
            var destino = await NombreCajaAsync(traslado.CajaDestinoId, cancellationToken);

            var ahora = DateTime.UtcNow;
            var reintegro = new MovimientoCajaDolares
            {
                AperturaCajaId = aperturaReintegroId,
                FechaMovimiento = ahora,
                Tipo = TipoMovimientoCaja.Ingreso,
                Concepto = ConceptoMovimientoCaja.TrasladoEntreCajas,
                MontoUsd = traslado.MontoUsd,
                Descripcion = $"Reintegro del traslado anulado a {destino}",
                Referencia = $"Traslado #{traslado.Id}",
                Observaciones = texto,
                Usuario = usuario,
                CreatedAt = ahora
            };
            context.MovimientosCajaDolares.Add(reintegro);
            await context.SaveChangesAsync(cancellationToken);

            traslado.Estado = EstadoTrasladoDolares.Anulado;
            traslado.AperturaResolucionId = aperturaReintegroId;
            traslado.MovimientoResolucionId = reintegro.Id;
            traslado.UsuarioResolucion = usuario;
            traslado.FechaResolucion = ahora;
            traslado.MotivoAnulacion = texto;
            traslado.UpdatedAt = ahora;
            traslado.UpdatedBy = usuario;
            auditoria?.AgregarEvento(ModuloAuditoria, AccionAnulacion, nameof(TrasladoDolares),
                $"Traslado #{traslado.Id}: US$ {traslado.MontoUsd:N2} a {destino} anulado; reintegro en el turno {aperturaReintegroId}. Motivo: {texto}");
            await context.SaveChangesAsync(cancellationToken);
            if (transaccion is not null)
                await transaccion.CommitAsync(cancellationToken);

            logger.LogInformation("Traslado de dólares {Id} anulado por {Usuario}: {Motivo}", traslado.Id, usuario, texto);
            return traslado;
        }

        public Task<IReadOnlyList<TrasladoDolaresResumen>> ObtenerEnTransitoAsync(int cajaId, CancellationToken cancellationToken = default) =>
            ResumirAsync(context.TrasladosDolares.AsNoTracking()
                    .Where(t => t.Estado == EstadoTrasladoDolares.EnTransito && (t.CajaOrigenId == cajaId || t.CajaDestinoId == cajaId)),
                t => t.CajaOrigenId == cajaId, cancellationToken);

        public Task<IReadOnlyList<TrasladoDolaresResumen>> ObtenerDelTurnoAsync(int aperturaId, CancellationToken cancellationToken = default) =>
            ResumirAsync(context.TrasladosDolares.AsNoTracking()
                    .Where(t => t.AperturaOrigenId == aperturaId || t.AperturaResolucionId == aperturaId),
                t => t.AperturaOrigenId == aperturaId, cancellationToken);

        public async Task<IReadOnlyList<(int Id, string Nombre)>> ObtenerCajasDestinoAsync(int cajaOrigenId, CancellationToken cancellationToken = default) =>
            (await context.Cajas.AsNoTracking()
                .Where(c => c.Id != cajaOrigenId && c.Activa && !c.IsDeleted)
                .OrderBy(c => c.Nombre)
                .Select(c => new { c.Id, c.Nombre })
                .ToListAsync(cancellationToken))
            .Select(c => (c.Id, c.Nombre))
            .ToList();

        private static async Task<IReadOnlyList<TrasladoDolaresResumen>> ResumirAsync(IQueryable<TrasladoDolares> consulta,
            Func<TrasladoDolares, bool> esSaliente, CancellationToken cancellationToken)
        {
            var filas = await consulta
                .Include(t => t.CajaOrigen).Include(t => t.CajaDestino)
                .OrderByDescending(t => t.FechaEnvio).ThenByDescending(t => t.Id)
                .ToListAsync(cancellationToken);
            return filas.Select(t => new TrasladoDolaresResumen(t.Id, t.CajaOrigen.Nombre, t.CajaDestino.Nombre, t.MontoUsd, t.Motivo, t.Estado,
                    t.UsuarioEnvio, t.FechaEnvio, t.UsuarioResolucion, t.FechaResolucion, t.MotivoAnulacion, esSaliente(t)))
                .ToList();
        }

        private void ExigirDisponible()
        {
            if (compuerta.MotivoDeBloqueo(context) is { } motivo)
                throw new InvalidOperationException("La caja en dólares no está disponible: " + motivo);
        }

        private static string ValidarMotivo(string? motivo, string que)
        {
            var texto = motivo?.Trim() ?? string.Empty;
            if (texto.Length < 5)
                throw new InvalidOperationException($"Indicá {que} (al menos 5 caracteres).");
            if (texto.Length > 300)
                throw new InvalidOperationException("El motivo no puede superar los 300 caracteres.");
            return texto;
        }

        private async Task<AperturaCaja> AbiertaAsync(int aperturaId, string para, CancellationToken cancellationToken)
        {
            var apertura = await AperturaCajaConcurrencia.LeerAsync(context, aperturaId, cancellationToken)
                ?? throw new InvalidOperationException("Apertura de caja no encontrada.");
            if (apertura.Cerrada)
                throw new InvalidOperationException($"No se puede {para} en una caja cerrada.");
            if (CajaService.EsAperturaVencida(apertura, reloj.HoyComercial, reloj.ZonaComercial))
                throw new InvalidOperationException("La caja quedó abierta desde el día anterior. Debés cerrarla antes de poder operar.");
            return apertura;
        }

        private async Task<string> NombreCajaAsync(int cajaId, CancellationToken cancellationToken) =>
            await context.Cajas.AsNoTracking().Where(c => c.Id == cajaId).Select(c => c.Nombre).FirstOrDefaultAsync(cancellationToken) ?? $"Caja {cajaId}";

        /// <summary>
        /// Lock de actualización de la fila del traslado y lectura FRESCA de la base (revisión de Codex): una entidad ya rastreada desde antes de
        /// esperar el lock podría seguir diciendo «en tránsito» aunque otra operación ya lo haya resuelto.
        /// </summary>
        private async Task<TrasladoDolares> BloquearYLeerAsync(int trasladoId, CancellationToken cancellationToken)
        {
            if (context.Database.IsSqlServer())
                await context.Database
                    .SqlQuery<int>($"SELECT [Id] AS [Value] FROM [TrasladosDolares] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = {trasladoId}")
                    .ToListAsync(cancellationToken);
            var traslado = await context.TrasladosDolares.FirstOrDefaultAsync(t => t.Id == trasladoId, cancellationToken)
                ?? throw new InvalidOperationException("El traslado no existe.");
            await context.Entry(traslado).ReloadAsync(cancellationToken);
            return traslado;
        }
    }
}
