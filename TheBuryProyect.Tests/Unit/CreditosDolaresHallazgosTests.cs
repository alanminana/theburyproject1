using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>Hallazgos de la revisión de ChatGPT sobre c413deae (2026-12-02), reproducidos y corregidos.</summary>
public sealed class CreditosDolaresHallazgosTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    public CreditosDolaresHallazgosTests() => _conn.Open();
    public void Dispose() => _conn.Dispose();

    private AppDbContext Ctx()
    {
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        ctx.Database.EnsureCreated();
        ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        return ctx;
    }

    private static Cuota CuotaUsd(int numero = 1) => new()
    {
        NumeroCuota = numero, FechaVencimiento = DateTime.UtcNow,
        MontoCapitalUsd = 7m, MontoInteresUsd = 3m, MontoTotalUsd = 10m, MontoPagadoUsd = 0m, MontoTotal = 1m
    };

    /// <summary>Crea (con la compuerta abierta) un crédito en dólares con una cuota y un cobro en dólares; devuelve sus ids.</summary>
    private async Task<(int CreditoId, int CuotaId, int PagoId)> CrearCreditoUsdAsync(string numero)
    {
        await using var ctx = Ctx();
        ctx.CreditosEnDolaresAutorizados = true;
        var credito = new Credito
        {
            ClienteId = 1, Numero = numero, Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 10m, TipoCambioOrigen = 1_600m
        };
        credito.Cuotas.Add(CuotaUsd());
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        var pago = new PagoCuota { CuotaId = credito.Cuotas.Single().Id, ImporteTotal = 8_000m, TipoCambioCobro = 1_600m, ImporteUsdAcreditado = 5m };
        ctx.PagosCuota.Add(pago);
        await ctx.SaveChangesAsync();
        return (credito.Id, credito.Cuotas.Single().Id, pago.Id);
    }

    // ---- Hallazgo 1: un cobro sin campos USD sobre un crédito en dólares también es una mezcla ----

    [Fact]
    public async Task H1_CobroSinCamposUsdSobreUnaCuotaEnDolares_SeRechaza_AunQueNoTengaDatosEnDolares()
    {
        var (_, cuotaId, _) = await CrearCreditoUsdAsync("U-H1");

        await using var ctx = Ctx();
        ctx.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 100m }); // moneda ambigua: sin cotización ni dólares
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());

        ctx.CreditosEnDolaresAutorizados = true;
        await Assert.ThrowsAsync<MezclaDeMonedasException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task H1_ModificarUnCobroEnDolaresYaGuardado_ExigeAutorizacion()
    {
        var (_, _, pagoId) = await CrearCreditoUsdAsync("U-H1b");

        await using var ctx = Ctx();
        var pago = await ctx.PagosCuota.ConCreditosEnDolares().SingleAsync(p => p.Id == pagoId);
        pago.Estado = EstadoPagoCuota.Anulado; // campo en pesos/estado: antes pasaba sin autorización

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
    }

    // ---- Hallazgo 2: toda modificación de una cuota de un crédito en dólares exige autorización ----

    [Fact]
    public async Task H2_ModificarEstadoOCamposEnPesosDeUnaCuotaEnDolares_ExigeAutorizacion()
    {
        var (_, cuotaId, _) = await CrearCreditoUsdAsync("U-H2");

        await using var ctx = Ctx();
        var cuota = await ctx.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId);
        cuota.Estado = EstadoCuota.Vencida;
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
        ctx.ChangeTracker.Clear();

        cuota = await ctx.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId);
        cuota.MontoPagado = 5m; // campo en pesos de una cuota en dólares
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => ctx.SaveChangesAsync());
    }

    [Fact]
    public async Task H2_ModificarCuotasDeCreditosEnPesos_SigueSiendoLibre_YNoConsultaDeMas()
    {
        await using var ctx = Ctx();
        var credito = new Credito { ClienteId = 1, Numero = "P-H2" };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoTotal = 1_000m });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();

        credito.Cuotas.Single().Estado = EstadoCuota.Vencida;
        credito.Cuotas.Single().MontoPagado = 10m;
        await ctx.SaveChangesAsync();

        ctx.ChangeTracker.Clear();
        var otra = await ctx.Cuotas.SingleAsync();
        otra.Estado = EstadoCuota.Pagada; // cuota cargada sin su crédito: el guard la resuelve y la deja pasar
        await ctx.SaveChangesAsync();
    }

    // ---- Hallazgo 3: otorgar exige cotización vigente; cobrar admite una vencida autorizada por un SuperAdmin ----

    [Theory]
    // operación, estado, autorización de cotización vencida, esperado (null = abre)
    [InlineData(OperacionCreditoDolares.Otorgar, EstadoCotizacionDolar.Vigente, false, null)]
    [InlineData(OperacionCreditoDolares.Otorgar, EstadoCotizacionDolar.Desactualizada, false, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente)]
    [InlineData(OperacionCreditoDolares.Otorgar, EstadoCotizacionDolar.Desactualizada, true, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente)]
    [InlineData(OperacionCreditoDolares.Cobrar, EstadoCotizacionDolar.Vigente, false, null)]
    [InlineData(OperacionCreditoDolares.Cobrar, EstadoCotizacionDolar.Desactualizada, false, CompuertaCreditosDolarizados.MotivoSinCotizacionVigente)]
    [InlineData(OperacionCreditoDolares.Cobrar, EstadoCotizacionDolar.Desactualizada, true, null)]
    [InlineData(OperacionCreditoDolares.Cobrar, EstadoCotizacionDolar.SinCotizacion, true, CompuertaCreditosDolarizados.MotivoSinCotizacion)]
    [InlineData(OperacionCreditoDolares.Cobrar, EstadoCotizacionDolar.SinCotizacion, false, CompuertaCreditosDolarizados.MotivoSinCotizacion)]
    public void H3_LaCotizacionSeExigeSegunLaOperacion(
        OperacionCreditoDolares operacion, EstadoCotizacionDolar estado, bool autorizacionVencida, string? esperado) =>
        Assert.Equal(esperado, CompuertaCreditosDolarizados.Evaluar(null, true, estado, 0, operacion, autorizacionVencida));

    [Fact]
    public void H3_LaAutorizacionDeCotizacionVencida_NecesitaMotivoYSuperAdmin()
    {
        Assert.False(new AutorizacionCotizacionVencida("", true).EsValida);
        Assert.False(new AutorizacionCotizacionVencida("motivo", false).EsValida);
        Assert.True(new AutorizacionCotizacionVencida("fin de semana largo sin publicación", true).EsValida);
    }

    // ---- Hallazgo 4: AcuerdoPagoCuotaCubierta queda protegido por el filtro ----

    [Fact]
    public async Task H4_LasCuotasCubiertasDeUnCreditoEnDolares_NoSeVenSinPedirlas()
    {
        var (_, cuotaId, _) = await CrearCreditoUsdAsync("U-H4");
        await using var ctx = Ctx();
        ctx.Database.ExecuteSqlRaw(
            "INSERT INTO \"AcuerdoPagoCuotasCubiertas\" (\"AcuerdoPagoId\",\"CuotaId\",\"Orden\",\"CapitalCubierto\",\"PunitorioCubierto\",\"IsDeleted\",\"CreatedAt\") " +
            $"VALUES (1,{cuotaId},1,10,0,0,'2026-01-01')");

        Assert.Equal(0, await ctx.AcuerdoPagoCuotasCubiertas.CountAsync());
        Assert.Equal(1, await ctx.AcuerdoPagoCuotasCubiertas.ConCreditosEnDolares().CountAsync());
    }

    // ---- Hallazgo 6: ninguna consulta ignora los filtros "a ciegas" sobre las entidades protegidas ----

    [Fact]
    public void H6_LosFiltrosDeLasEntidadesProtegidas_TienenNombreYElSoloPesosEsUnoMas()
    {
        using var ctx = Ctx();
        var protegidas = new[]
        {
            typeof(Credito), typeof(Cuota), typeof(PagoCuota), typeof(PunitorioAplicado), typeof(AcuerdoPago),
            typeof(AlertaCobranza), typeof(ContratoVentaCredito), typeof(AcuerdoPagoCuotaCubierta)
        };

        foreach (var tipo in protegidas)
        {
            var filtros = ctx.Model.FindEntityType(tipo)!.GetDeclaredQueryFilters();
            Assert.Contains(filtros, f => f.Key == CreditosDolaresModelConfiguration.FiltroSoloPesosFijos);
            Assert.DoesNotContain(filtros, f => f.Key is null); // un filtro anónimo no puede convivir con los nombrados
        }
    }

    // ---- Revisión de Codex (tanda de lectores): la autorización es POR OPERACIÓN ----

    [Fact]
    public async Task Autorizacion_CobrarNoPermiteOtorgar_YOtorgarNoPermiteCobrar()
    {
        var (_, cuotaId, _) = await CrearCreditoUsdAsync("U-OP");

        await using (var cobrando = Ctx())
        {
            cobrando.OperacionAutorizada = OperacionCreditoDolares.Cobrar;
            cobrando.Creditos.Add(new Credito
            {
                ClienteId = 1, Numero = "U-OP2", Modalidad = ModalidadCredito.Dolares, MontoFinanciadoUsd = 10m, TipoCambioOrigen = 1_600m
            });
            await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => cobrando.SaveChangesAsync()); // «cobrar» no da de alta créditos
        }

        await using (var otorgando = Ctx())
        {
            otorgando.OperacionAutorizada = OperacionCreditoDolares.Otorgar;
            otorgando.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 100m, TipoCambioCobro = 1_600m, ImporteUsdAcreditado = 1m });
            await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => otorgando.SaveChangesAsync()); // «otorgar» no registra cobros
        }

        await using (var cobrandoOk = Ctx())
        {
            cobrandoOk.OperacionAutorizada = OperacionCreditoDolares.Cobrar;
            cobrandoOk.PagosCuota.Add(new PagoCuota { CuotaId = cuotaId, ImporteTotal = 1_600m, TipoCambioCobro = 1_600m, ImporteUsdAcreditado = 1m });
            var cuota = await cobrandoOk.Cuotas.ConCreditosEnDolares().SingleAsync(c => c.Id == cuotaId);
            cuota.MontoPagadoUsd += 1m;                                // un cobro SÍ puede actualizar la cuota
            await cobrandoOk.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task UpdateCompletoDeUnaEntidadEnPesos_NoEsUnCambioEnDolares()
    {
        await using var ctx = Ctx();
        var credito = new Credito { ClienteId = 1, Numero = "P-UP" };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow, MontoTotal = 100m });
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        var pago = new PagoCuota { CuotaId = credito.Cuotas.Single().Id, ImporteTotal = 50m };
        ctx.PagosCuota.Add(pago);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        // Update() marca TODAS las columnas como modificadas, también las de dólares, que siguen en null.
        var cuotaOriginal = await ctx.Cuotas.AsNoTracking().SingleAsync();
        var pagoOriginal = await ctx.PagosCuota.AsNoTracking().SingleAsync();
        ctx.ChangeTracker.Clear();

        var cuota = new Cuota
        {
            Id = cuotaOriginal.Id, CreditoId = cuotaOriginal.CreditoId, NumeroCuota = 1, FechaVencimiento = cuotaOriginal.FechaVencimiento,
            MontoTotal = 100m, MontoPagado = 50m, RowVersion = cuotaOriginal.RowVersion, CreatedAt = cuotaOriginal.CreatedAt
        };
        ctx.Cuotas.Update(cuota);
        ctx.PagosCuota.Update(new PagoCuota
        {
            Id = pagoOriginal.Id, CuotaId = cuota.Id, ImporteTotal = 50m, MedioPago = "Efectivo", RowVersion = pagoOriginal.RowVersion, CreatedAt = pagoOriginal.CreatedAt
        });
        await ctx.SaveChangesAsync();
    }
}
