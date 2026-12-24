using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// H-24 (regla aprobada por el propietario) - concurrencia REAL en SQL Server (efimero) entre la BAJA de un cliente y el
// ALTA de un credito para ese mismo cliente.
//
// Regla: no se puede dar de baja a un cliente con creditos vigentes. Sin serializacion, la baja comprobaba "no tiene
// creditos" y el alta insertaba el credito antes del UPDATE de la baja: quedaba un credito vigente de un cliente dado de baja.
// Con la correccion ambos toman el lock de la fila de Clientes: o gana el credito (la baja se rechaza) o gana la baja
// (el credito se rechaza). Se comprueba el estado FINAL de la base.
//
// Mismo gate que los demas harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catalogo "qa_fin_conc*"), con RCSI 0 y 1.
// ---------------------------------------------------------------------------------------------

public sealed class ClienteBajaSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_clientebaja";
}

public class ClienteBajaVsCreditoSqlServerTests : IClassFixture<ClienteBajaSqlHostFixture>
{
    private static readonly TimeSpan EsperaCompuerta = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(7);

    private readonly ClienteBajaSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public ClienteBajaVsCreditoSqlServerTests(ClienteBajaSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    private static GatePlan AntesDelUpdateDeLaBaja() =>
        new("antes-del-update-cliente", sql => sql.Contains("UPDATE [Clientes]", StringComparison.Ordinal));

    private static GatePlan AntesDelInsertDelCredito() =>
        new("antes-del-insert-credito", sql => sql.Contains("INSERT INTO [Creditos]", StringComparison.Ordinal));

    private async Task<int> CrearClienteAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            Nombre = "Baja",
            Apellido = "Concurrente",
            TipoDocumento = "DNI",
            NumeroDocumento = doc,
            Email = $"{doc}@test.invalid",
            Telefono = "1100000000",
            Domicilio = "Calle 1",
            Localidad = "CABA",
            Provincia = "CABA",
            CodigoPostal = "1000",
            Activo = true
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return cliente.Id;
    }

    private async Task<(bool eliminado, int creditos)> EstadoFinalAsync(int clienteId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var eliminado = await ctx.Clientes.AsNoTracking().Where(c => c.Id == clienteId).Select(c => c.IsDeleted).SingleAsync();
        var creditos = await ctx.Creditos.AsNoTracking().CountAsync(c => c.ClienteId == clienteId && !c.IsDeleted);
        return (eliminado, creditos);
    }

    private Task<string> Baja(int clienteId, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IClienteService>();
                return await svc.DeleteAsync(clienteId) ? "OK" : "NO_ENCONTRADO";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    private Task<string> AltaCredito(int clienteId, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<ICreditoService>();
                var vm = await svc.CreateAsync(new CreditoViewModel { ClienteId = clienteId, MontoSolicitado = 0m });
                return $"OK({vm.Id})";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    private static string Clasificar(Exception ex)
    {
        for (Exception? e = ex; e != null; e = e.InnerException)
            if (e is SqlException sql && sql.Errors.Cast<SqlError>().Any(x => x.Number == 1205))
                return "DEADLOCK_VICTIMA";
        return $"{ex.GetType().Name}: {ex.Message}";
    }

    private async Task<bool> LlegoALaCompuertaAsync(GatePlan plan, Task<string> operacion)
    {
        var llego = await Task.WhenAny(plan.Reached.Task, operacion, Task.Delay(EsperaCompuerta)) == plan.Reached.Task;
        if (!llego)
        {
            _out.WriteLine($"--- no llego a la compuerta {plan.Nombre} ---");
            foreach (var l in plan.Trace) _out.WriteLine("  " + l);
        }
        return llego;
    }

    /// <summary>true si la operacion quedo BLOQUEADA esperando un lock de fila (se observa en el motor, no con una espera fija).</summary>
    private async Task<bool> QuedaBloqueadaAsync(Task<string> operacion)
    {
        var limite = DateTime.UtcNow + EsperaObservacion * 2;
        while (DateTime.UtcNow < limite)
        {
            if (operacion.IsCompleted) return false;
            await using var cn = new SqlConnection(_fx.ConnectionString);
            await cn.OpenAsync();
            await using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE blocking_session_id <> 0 AND database_id = DB_ID()";
            if ((int)(await cmd.ExecuteScalarAsync())! > 0) return true;
            await Task.Delay(100);
        }
        return false;
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-00] el catalogo corre con el modo de aislamiento pedido (RCSI)")]
    public void ModoDeAislamientoEsElPedido()
    {
        var pedido = Environment.GetEnvironmentVariable("QA_FIN_CONC_RCSI") == "1";
        Assert.Equal(pedido, _fx.RcsiActivo);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-01] baja en vuelo (comprobacion hecha) + alta de credito: gana la baja y el credito se rechaza; nunca credito vigente con cliente dado de baja")]
    public async Task BajaEnVuelo_AltaDeCredito_NoQuedaCreditoVigenteDeClienteDadoDeBaja()
    {
        var cliente = await CrearClienteAsync();
        var plan = AntesDelUpdateDeLaBaja();
        var baja = Baja(cliente, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, baja), "la baja debia llegar a la compuerta (sin creditos comprobado, sin actualizar)");

        var alta = AltaCredito(cliente);
        var bloqueada = await QuedaBloqueadaAsync(alta);

        plan.Release.TrySetResult();
        var rBaja = await baja;
        var rAlta = await alta;
        _out.WriteLine($"baja: {rBaja}; alta: {rAlta} (bloqueada: {bloqueada})");

        var (eliminado, creditos) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "el alta de credito debia esperar el lock de la baja");
        Assert.Equal("OK", rBaja);
        Assert.StartsWith("RECHAZADA", rAlta);
        Assert.True(eliminado);
        Assert.Equal(0, creditos);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-02] alta de credito en vuelo (sin insertar) + baja: gana el credito y la baja se rechaza; el cliente sigue activo")]
    public async Task AltaEnVuelo_Baja_GanaElCreditoYLaBajaSeRechaza()
    {
        var cliente = await CrearClienteAsync();
        var plan = AntesDelInsertDelCredito();
        var alta = AltaCredito(cliente, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, alta), "el alta debia llegar a la compuerta (cliente validado, sin insertar)");

        var baja = Baja(cliente);
        var bloqueada = await QuedaBloqueadaAsync(baja);

        plan.Release.TrySetResult();
        var rAlta = await alta;
        var rBaja = await baja;
        _out.WriteLine($"alta: {rAlta}; baja: {rBaja} (bloqueada: {bloqueada})");

        var (eliminado, creditos) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "la baja debia esperar el lock del alta de credito");
        Assert.StartsWith("OK(", rAlta);
        Assert.StartsWith("RECHAZADA", rBaja);
        Assert.False(eliminado);
        Assert.Equal(1, creditos);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-03] secuencial: cliente con credito vigente no se da de baja; sin creditos si; dado de baja no admite creditos ni se reactiva")]
    public async Task Secuencial_ConCreditoVigente_Rechaza_SinCreditos_Acepta()
    {
        var conCredito = await CrearClienteAsync();
        Assert.StartsWith("OK(", await AltaCredito(conCredito));
        Assert.StartsWith("RECHAZADA", await Baja(conCredito));
        Assert.False((await EstadoFinalAsync(conCredito)).eliminado);

        var libre = await CrearClienteAsync();
        Assert.Equal("OK", await Baja(libre));
        var (eliminado, creditos) = await EstadoFinalAsync(libre);
        Assert.True(eliminado);
        Assert.Equal(0, creditos);

        Assert.StartsWith("RECHAZADA", await AltaCredito(libre));
        Assert.True((await EstadoFinalAsync(libre)).eliminado);
        Assert.Equal("NO_ENCONTRADO", await Baja(libre));
    }

    private async Task<Venta> CrearVentaACreditoAsync(int clienteId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var venta = new Venta
        {
            Numero = "H24-" + Guid.NewGuid().ToString("N")[..8],
            ClienteId = clienteId,
            FechaVenta = DateTime.UtcNow,
            Estado = EstadoVenta.PendienteFinanciacion,
            TipoPago = TipoPago.CreditoPersonal,
            Subtotal = 1000m,
            Total = 1000m
        };
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();
        return venta;
    }

    private Task<string> AltaCreditoDeVenta(Venta venta, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IVentaService>();
                await svc.CrearCreditoPendienteParaVentaAsync(venta);
                return "OK";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-04] baja en vuelo + credito pendiente creado desde una VENTA: gana la baja y el credito se rechaza")]
    public async Task BajaEnVuelo_CreditoDesdeVenta_SeRechaza()
    {
        var cliente = await CrearClienteAsync();
        var venta = await CrearVentaACreditoAsync(cliente);
        var plan = AntesDelUpdateDeLaBaja();
        var baja = Baja(cliente, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, baja));

        var alta = AltaCreditoDeVenta(venta);
        var bloqueada = await QuedaBloqueadaAsync(alta);

        plan.Release.TrySetResult();
        var rBaja = await baja;
        var rAlta = await alta;
        _out.WriteLine($"baja: {rBaja}; alta desde venta: {rAlta} (bloqueada: {bloqueada})");

        var (eliminado, creditos) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "el alta desde la venta debia esperar el lock de la baja");
        Assert.Equal("OK", rBaja);
        Assert.StartsWith("RECHAZADA", rAlta);
        Assert.True(eliminado);
        Assert.Equal(0, creditos);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-05] cuota que se reabre bajo el lock del credito (punitorio/cobro) mientras se da de baja: la baja espera y se rechaza por la deuda")]
    public async Task CuotaReabiertaBajoLockDelCredito_LaBajaEsperaYSeRechaza()
    {
        var cliente = await CrearClienteAsync();
        int creditoId;
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var credito = new Credito { ClienteId = cliente, Numero = "H24-" + Guid.NewGuid().ToString("N")[..8], Estado = EstadoCredito.Finalizado, SaldoPendiente = 0m };
            ctx.Creditos.Add(credito);
            await ctx.SaveChangesAsync();
            creditoId = credito.Id;
            ctx.Cuotas.Add(new Cuota { CreditoId = credito.Id, NumeroCuota = 1, MontoCapital = 100m, MontoTotal = 100m, MontoPagado = 100m, Estado = EstadoCuota.Pagada, FechaVencimiento = DateTime.UtcNow.AddDays(-5) });
            await ctx.SaveChangesAsync();
        }

        // Un "punitorio" toma el lock del credito y reabre la cuota, pero todavia no confirma.
        await using var cn = new SqlConnection(_fx.ConnectionString);
        await cn.OpenAsync();
        await using var tx = (SqlTransaction)await cn.BeginTransactionAsync();
        await using (var cmd = cn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT [Id] FROM [Creditos] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = @id; UPDATE [Cuotas] SET [Estado] = 0, [MontoPagado] = 0 WHERE [CreditoId] = @id";
            cmd.Parameters.AddWithValue("@id", creditoId);
            await cmd.ExecuteNonQueryAsync();
        }

        var baja = Baja(cliente);
        var bloqueada = await QuedaBloqueadaAsync(baja);
        await tx.CommitAsync();
        var rBaja = await baja;
        _out.WriteLine($"baja: {rBaja} (bloqueada: {bloqueada})");

        var (eliminado, _) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "la baja debia esperar el lock del credito");
        Assert.StartsWith("RECHAZADA", rBaja);
        Assert.False(eliminado);
    }

    private Task<string> ActualizarCredito(int creditoId, int clienteId, string numero, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<ICreditoService>();
                var ok = await svc.UpdateAsync(new CreditoViewModel { Id = creditoId, ClienteId = clienteId, Numero = numero, MontoSolicitado = 0m, Estado = EstadoCredito.Aprobado });
                return ok ? "OK" : "NO_ACTUALIZADO";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-06] actualizacion en vuelo de un credito cerrado (lo reabre a Aprobado) + baja: gana la actualizacion y la baja se rechaza")]
    public async Task ActualizacionEnVuelo_ReabreCreditoCerrado_LaBajaSeRechaza()
    {
        var cliente = await CrearClienteAsync();
        int creditoId;
        var numeroCredito = "H24U-" + Guid.NewGuid().ToString("N")[..8];
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var credito = new Credito { ClienteId = cliente, Numero = numeroCredito, Estado = EstadoCredito.Finalizado, SaldoPendiente = 0m };
            ctx.Creditos.Add(credito);
            await ctx.SaveChangesAsync();
            creditoId = credito.Id;
        }

        var plan = new GatePlan("antes-del-update-credito", sql => sql.Contains("UPDATE [Creditos]", StringComparison.Ordinal));
        var update = ActualizarCredito(creditoId, cliente, numeroCredito, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, update), "la actualizacion debia llegar a la compuerta (cliente verificado, sin guardar)");

        var baja = Baja(cliente);
        var bloqueada = await QuedaBloqueadaAsync(baja);

        plan.Release.TrySetResult();
        var rUpdate = await update;
        var rBaja = await baja;
        _out.WriteLine($"update: {rUpdate}; baja: {rBaja} (bloqueada: {bloqueada})");

        var (eliminado, _) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "la baja debia esperar el lock de la actualizacion");
        Assert.Equal("OK", rUpdate);
        Assert.StartsWith("RECHAZADA", rBaja);
        Assert.False(eliminado);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-07] cobro (Credito y luego scoring que actualiza el Cliente) en vuelo + baja: sin deadlock; el cobro termina y la baja se resuelve despues")]
    public async Task CobroConScoring_VsBaja_SinDeadlock()
    {
        var cliente = await CrearClienteAsync();
        int creditoId;
        using (var scope = _fx.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var credito = new Credito { ClienteId = cliente, Numero = "H24C-" + Guid.NewGuid().ToString("N")[..8], Estado = EstadoCredito.Finalizado, SaldoPendiente = 0m };
            ctx.Creditos.Add(credito);
            await ctx.SaveChangesAsync();
            creditoId = credito.Id;
        }

        await using var cn = new SqlConnection(_fx.ConnectionString);
        await cn.OpenAsync();
        await using var tx = (SqlTransaction)await cn.BeginTransactionAsync();
        await using (var cmd = cn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT [Id] FROM [Creditos] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = @id";
            cmd.Parameters.AddWithValue("@id", creditoId);
            await cmd.ExecuteScalarAsync();
        }

        var baja = Baja(cliente);
        var bloqueada = await QuedaBloqueadaAsync(baja);

        // El cobro recalcula el scoring: actualiza la fila del Cliente MIENTRAS la baja espera. Con el orden Cliente -> Credito
        // (la baja ya tendria el lock del cliente) esto formaba un ciclo; con Credito -> Cliente no.
        var scoringOk = true;
        try
        {
            await using var cmd2 = cn.CreateCommand();
            cmd2.Transaction = tx;
            cmd2.CommandText = "SET LOCK_TIMEOUT 5000; UPDATE [Clientes] SET [UpdatedAt] = SYSUTCDATETIME() WHERE [Id] = @c";
            cmd2.Parameters.AddWithValue("@c", cliente);
            await cmd2.ExecuteNonQueryAsync();
        }
        catch (SqlException ex)
        {
            scoringOk = false;
            _out.WriteLine("scoring fallo: " + ex.Number + " " + ex.Message);
        }
        if (scoringOk) await tx.CommitAsync(); else await tx.RollbackAsync();

        var rBaja = await baja;
        _out.WriteLine($"baja: {rBaja} (bloqueada: {bloqueada}); scoringOk: {scoringOk}");

        Assert.True(bloqueada, "la baja debia esperar el lock del credito");
        Assert.True(scoringOk, "el scoring del cobro no debe quedar bloqueado por la baja (ciclo de locks)");
        Assert.NotEqual("DEADLOCK_VICTIMA", rBaja);
        Assert.Equal("OK", rBaja);
        Assert.True((await EstadoFinalAsync(cliente)).eliminado);
    }

    private async Task<int> CrearCotizacionCreditoAsync(int clienteId)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var suf = Guid.NewGuid().ToString("N")[..6];
        var categoria = new Categoria { Nombre = "CatH24" + suf, Codigo = "H24C" + suf };
        var marca = new Marca { Nombre = "MarH24" + suf, Codigo = "H24M" + suf };
        ctx.Categorias.Add(categoria);
        ctx.Marcas.Add(marca);
        await ctx.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = "H24P" + suf, Nombre = "Producto H24 " + suf, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 50m, PrecioVenta = 100m, StockActual = 10m, StockMinimo = 0m, Activo = true
        };
        ctx.Productos.Add(producto);
        await ctx.SaveChangesAsync();
        // Cliente apto para credito personal: CUIL y documentacion verificada.
        var cli = await ctx.Clientes.SingleAsync(c => c.Id == clienteId);
        cli.CuilCuit = "20301112225";
        cli.TipoEmpleo = "Relacion de dependencia";
        cli.Sueldo = 900000m;
        cli.TieneReciboSueldo = true;
        cli.PuntajeRiesgo = 9m;
        // Consulta BCRA exitosa y vigente: el test no debe depender de la API externa (con ServiceUnavailable la venta pasaba a
        // PendienteAutorizacion y el credito no se insertaba nunca).
        var ahoraBcra = DateTime.UtcNow;
        cli.SituacionCrediticiaBcra = 1;
        cli.SituacionCrediticiaDescripcion = "Normal";
        cli.SituacionCrediticiaPeriodo = ahoraBcra.ToString("yyyyMM");
        cli.SituacionCrediticiaUltimaConsultaUtc = ahoraBcra;
        cli.SituacionCrediticiaConsultaOk = true;
        cli.SituacionCrediticiaBcraUltimoExito = 1;
        cli.SituacionCrediticiaDescripcionUltimoExito = "Normal";
        cli.SituacionCrediticiaPeriodoUltimoExito = ahoraBcra.ToString("yyyyMM");
        cli.SituacionCrediticiaUltimoExitoUtc = ahoraBcra;
        foreach (var tipo in new[] { TipoDocumentoCliente.DNI, TipoDocumentoCliente.ReciboSueldo, TipoDocumentoCliente.Servicio, TipoDocumentoCliente.ConstanciaCUIL })
            ctx.DocumentosCliente.Add(new DocumentoCliente
            {
                ClienteId = clienteId, TipoDocumento = tipo, NombreArchivo = tipo + ".pdf", RutaArchivo = "/tmp/" + tipo + ".pdf",
                TipoMIME = "application/pdf", TamanoBytes = 10, Estado = EstadoDocumento.Verificado,
                FechaVerificacion = DateTime.UtcNow, VerificadoPor = "h24"
            });
        await ctx.SaveChangesAsync();

        var cot = new Cotizacion
        {
            Numero = "COT-H24-" + suf, Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida, ClienteId = clienteId,
            Subtotal = 200m, TotalBase = 200m, MedioPagoSeleccionado = CotizacionMedioPagoTipo.CreditoPersonal,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = producto.Id, CodigoProductoSnapshot = producto.Codigo, NombreProductoSnapshot = producto.Nombre,
                    Cantidad = 2, PrecioUnitarioSnapshot = 100m, Subtotal = 200m
                }
            }
        };
        ctx.Cotizaciones.Add(cot);
        await ctx.SaveChangesAsync();
        return cot.Id;
    }

    private Task<string> ConvertirCotizacion(int cotizacionId, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<ICotizacionConversionService>();
                var r = await svc.ConvertirAVentaAsync(cotizacionId, new CotizacionConversionRequest { UsarPrecioCotizado = true, ConfirmarAdvertencias = true }, "h24");
                return r.Exitoso ? $"OK({r.VentaId})" : "RECHAZADA: " + string.Join(" | ", r.Errores);
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-08] baja en vuelo + conversion de cotizacion a venta con credito personal: gana la baja; no queda venta ni credito")]
    public async Task BajaEnVuelo_ConversionDeCotizacionACredito_SeRechazaSinResiduos()
    {
        var cliente = await CrearClienteAsync();
        var cotizacion = await CrearCotizacionCreditoAsync(cliente);
        var plan = AntesDelUpdateDeLaBaja();
        var baja = Baja(cliente, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, baja));

        var conversion = ConvertirCotizacion(cotizacion);
        await Task.WhenAny(conversion, Task.Delay(TimeSpan.FromSeconds(8)));   // puede bloquearse o rechazarse antes (cliente ya validado)
        plan.Release.TrySetResult();
        var rBaja = await baja;
        var rConv = await conversion;
        _out.WriteLine($"baja: {rBaja}; conversion: {rConv}");

        var (eliminado, creditos) = await EstadoFinalAsync(cliente);
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ventas = await ctx.Ventas.AsNoTracking().CountAsync(v => v.ClienteId == cliente);
        Assert.Equal("OK", rBaja);
        Assert.StartsWith("RECHAZADA", rConv);
        Assert.True(eliminado);
        Assert.Equal(0, creditos);
        Assert.Equal(0, ventas);
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-09] conversion de cotizacion con credito en vuelo (sin insertar el credito) + baja: gana la conversion y la baja se rechaza")]
    public async Task ConversionEnVuelo_ConCreditoPersonal_LaBajaSeRechaza()
    {
        var cliente = await CrearClienteAsync();
        var cotizacion = await CrearCotizacionCreditoAsync(cliente);
        var plan = AntesDelInsertDelCredito();
        var conversion = ConvertirCotizacion(cotizacion, plan);
        var llego = await LlegoALaCompuertaAsync(plan, conversion);
        if (!llego)
        {
            // La conversion no llego a crear el credito (p. ej. validacion crediticia del entorno): se informa el motivo real.
            var resultado = await conversion;
            using var diag = _fx.Services.CreateScope();
            var dctx = diag.ServiceProvider.GetRequiredService<AppDbContext>();
            var v = await dctx.Ventas.AsNoTracking().Where(x => x.ClienteId == cliente)
                .Select(x => new { x.Estado, x.RequiereAutorizacion, x.EstadoAutorizacion, x.CreditoId, x.TipoPago, x.MotivoAutorizacion }).ToListAsync();
            Assert.Fail("la conversion no llego a insertar el credito: " + resultado + " | ventas: "
                + string.Join("; ", v.Select(x => $"{x.Estado}/{x.TipoPago}/RequiereAut={x.RequiereAutorizacion}/{x.EstadoAutorizacion}/Credito={x.CreditoId}/{x.MotivoAutorizacion}")));
        }

        var baja = Baja(cliente);
        var bloqueada = await QuedaBloqueadaAsync(baja);

        plan.Release.TrySetResult();
        var rConv = await conversion;
        var rBaja = await baja;
        _out.WriteLine($"conversion: {rConv}; baja: {rBaja} (bloqueada: {bloqueada})");

        var (eliminado, creditos) = await EstadoFinalAsync(cliente);
        Assert.True(bloqueada, "la baja debia esperar el lock de la conversion");
        Assert.StartsWith("OK(", rConv);
        Assert.StartsWith("RECHAZADA", rBaja);
        Assert.False(eliminado);
        Assert.Equal(1, creditos);
    }

    private Task<string> AltaCliente(string tipo, string numero, string? cuil, GatePlan? plan = null) =>
        Task.Run(async () =>
        {
            try
            {
                ConcGateInterceptor.Plan.Value = plan;
                using var scope = _fx.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IClienteService>();
                var cliente = await svc.CreateAsync(new Cliente
                {
                    Nombre = "Cuil",
                    Apellido = "Concurrente",
                    TipoDocumento = tipo,
                    NumeroDocumento = numero,
                    CuilCuit = cuil,
                    Email = $"{numero}@test.invalid",
                    Telefono = "1100000000",
                    Domicilio = "Calle 1",
                    Localidad = "CABA",
                    Provincia = "CABA",
                    CodigoPostal = "1000",
                    Activo = true
                });
                return $"OK({cliente.Id})";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
            finally
            {
                ConcGateInterceptor.Plan.Value = null;
            }
        });

    // Revisión T3 (2026-12-23): sin el lock del CUIL, la segunda alta controlaba mientras la primera todavía no había insertado y se
    // guardaban las dos. Distinto tipo y número (DNI y CUIT) para que no las frene antes el índice único del documento.
    [SqlServerConcFact(DisplayName = "H-24 [BAJA-10] dos altas a la vez con el mismo CUIL (DNI y CUIT): la segunda espera a la primera y se rechaza; queda un solo cliente con ese CUIL")]
    public async Task DosAltasConElMismoCuil_LaSegundaEsperaYSeRechaza()
    {
        var dni = Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var cuil = CuilHelper.CuilesDePersona(dni).First();
        var plan = new GatePlan("antes-del-insert-cliente", sql => sql.Contains("INSERT INTO [Clientes]", StringComparison.Ordinal));
        var primera = AltaCliente("DNI", dni, cuil, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, primera), "la primera alta debia llegar a la compuerta (controles hechos, sin insertar)");

        var segunda = AltaCliente("CUIT", cuil, cuil);
        var bloqueada = await QuedaBloqueadaAsync(segunda);

        plan.Release.TrySetResult();
        var rPrimera = await primera;
        var rSegunda = await segunda;
        _out.WriteLine($"primera: {rPrimera}; segunda: {rSegunda} (bloqueada: {bloqueada})");

        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var conEseCuil = await ctx.Clientes.AsNoTracking().CountAsync(c => !c.IsDeleted && c.CuilCuit == cuil);
        Assert.True(bloqueada, "la segunda alta debia esperar el lock del CUIL");
        Assert.StartsWith("OK(", rPrimera);
        Assert.StartsWith("RECHAZADA: Ya existe otro cliente con el mismo CUIL", rSegunda);
        Assert.Equal(1, conEseCuil);
    }

    private async Task<int> ClientesConCuilAsync(string cuil)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.Clientes.AsNoTracking().CountAsync(c => !c.IsDeleted && c.CuilCuit == cuil);
    }

    // Revisión del lock (2026-12-23): la edición y «Completar datos» toman el mismo lock que el alta. Sin él, controlaban el CUIL
    // mientras el alta todavía no había insertado y quedaban dos clientes con el mismo CUIL.
    [SqlServerConcFact(DisplayName = "H-24 [BAJA-11] alta en vuelo + edición de otro cliente que pasa a ese mismo CUIL (CUIT): la edición espera al alta y se rechaza")]
    public async Task AltaEnVuelo_EdicionAlMismoCuil_EsperaYSeRechaza()
    {
        var dni = Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var cuil = CuilHelper.CuilesDePersona(dni).First();
        var otroId = await CrearClienteAsync();

        var plan = new GatePlan("antes-del-insert-cliente", sql => sql.Contains("INSERT INTO [Clientes]", StringComparison.Ordinal));
        var alta = AltaCliente("DNI", dni, cuil, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, alta), "el alta debia llegar a la compuerta (controles hechos, sin insertar)");

        var edicion = Task.Run(async () =>
        {
            try
            {
                using var scope = _fx.Services.CreateScope();
                var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var otro = await ctx.Clientes.AsNoTracking().SingleAsync(c => c.Id == otroId);
                otro.TipoDocumento = "CUIT";
                otro.NumeroDocumento = cuil;
                otro.CuilCuit = cuil;
                await scope.ServiceProvider.GetRequiredService<IClienteService>().UpdateAsync(otro, actualizarConfiguracionCredito: false);
                return "OK";
            }
            catch (InvalidOperationException ex)
            {
                return "RECHAZADA: " + ex.Message;
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
        });
        var bloqueada = await QuedaBloqueadaAsync(edicion);

        plan.Release.TrySetResult();
        var rAlta = await alta;
        var rEdicion = await edicion;
        _out.WriteLine($"alta: {rAlta}; edicion: {rEdicion} (bloqueada: {bloqueada})");

        Assert.True(bloqueada, "la edicion debia esperar el lock del CUIL");
        Assert.StartsWith("OK(", rAlta);
        Assert.StartsWith("RECHAZADA: Ya existe otro cliente con el mismo CUIL", rEdicion);
        Assert.Equal(1, await ClientesConCuilAsync(cuil));
    }

    [SqlServerConcFact(DisplayName = "H-24 [BAJA-12] alta en vuelo + «Completar datos» de un cliente sin documento con ese mismo CUIL (CUIT): espera al alta y se rechaza")]
    public async Task AltaEnVuelo_CompletarDatosConElMismoCuil_EsperaYSeRechaza()
    {
        var dni = Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var cuil = CuilHelper.CuilesDePersona(dni).First();
        int sinDocumentoId;
        using (var scope = _fx.Services.CreateScope())
        {
            // Sin número de documento: «Completar datos» lo carga. El tipo distinto en cada corrida evita el índice único (tipo, número).
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sinDocumento = new Cliente
            {
                Nombre = "Completar",
                Apellido = "Concurrente",
                TipoDocumento = Guid.NewGuid().ToString("N")[..8],
                NumeroDocumento = string.Empty,
                Email = $"completar-{dni}@test.invalid",
                Telefono = "3415550000",
                Domicilio = "Calle 1",
                Localidad = "CABA",
                Provincia = "CABA",
                CodigoPostal = "1000",
                Activo = true
            };
            ctx.Clientes.Add(sinDocumento);
            await ctx.SaveChangesAsync();
            sinDocumentoId = sinDocumento.Id;
        }

        var plan = new GatePlan("antes-del-insert-cliente", sql => sql.Contains("INSERT INTO [Clientes]", StringComparison.Ordinal));
        var alta = AltaCliente("DNI", dni, cuil, plan);
        Assert.True(await LlegoALaCompuertaAsync(plan, alta), "el alta debia llegar a la compuerta (controles hechos, sin insertar)");

        var completar = Task.Run(async () =>
        {
            try
            {
                using var scope = _fx.Services.CreateScope();
                var resultado = await scope.ServiceProvider.GetRequiredService<IClienteDatosContractualesService>().ActualizarAsync(new ClienteDatosContractualesDto
                {
                    ClienteId = sinDocumentoId,
                    Nombre = "Completar",
                    Apellido = "Concurrente",
                    TipoDocumento = "CUIT",
                    NumeroDocumento = cuil,
                    Domicilio = "Calle 1",
                    Localidad = "CABA",
                    Telefono = "3415550000"
                });
                return resultado.Exito ? "OK" : "RECHAZADA: " + string.Join(" | ", resultado.Errores);
            }
            catch (Exception ex)
            {
                return Clasificar(ex);
            }
        });
        var bloqueada = await QuedaBloqueadaAsync(completar);

        plan.Release.TrySetResult();
        var rAlta = await alta;
        var rCompletar = await completar;
        _out.WriteLine($"alta: {rAlta}; completar: {rCompletar} (bloqueada: {bloqueada})");

        Assert.True(bloqueada, "completar datos debia esperar el lock del CUIL");
        Assert.StartsWith("OK(", rAlta);
        Assert.StartsWith("RECHAZADA: Ya existe otro cliente con el mismo CUIL", rCompletar);
        Assert.Equal(1, await ClientesConCuilAsync(cuil));
    }
}
