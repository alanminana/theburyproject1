using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Controles de servidor de las decisiones del 2026-12-23 (SQLite, datos sintéticos): evalúan el registro, no la tabla de
/// inconsistencias, y el envío con domicilio provisional se rechaza en el punto único de guardado.
/// </summary>
public sealed class RestriccionesOperativasTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;

    public RestriccionesOperativasTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private async Task<Cliente> ClienteAsync(bool activo = true, CondicionIvaCliente condicion = CondicionIvaCliente.ConsumidorFinal)
    {
        var c = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = Random.Shared.Next(20_000_000, 40_000_000).ToString(), Apellido = "Sintetico",
            Nombre = "Cliente", Domicilio = "Calle 1", Activo = activo, CondicionIva = condicion,
        };
        _db.Clientes.Add(c);
        await _db.SaveChangesAsync();
        return c;
    }

    private async Task<List<Producto>> ProductosAsync(params bool[] activos)
    {
        var categoria = new Categoria { Codigo = "CAT-RO", Nombre = "Cat" };
        var marca = new Marca { Codigo = "MAR-RO", Nombre = "Marca" };
        _db.AddRange(categoria, marca);
        await _db.SaveChangesAsync();
        var productos = activos.Select((a, i) => new Producto
        {
            Codigo = $"PRO-{i:D2}", Nombre = $"Producto {i}", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, Activo = a,
        }).ToList();
        _db.Productos.AddRange(productos);
        await _db.SaveChangesAsync();
        return productos;
    }

    [Fact]
    public async Task ClienteInactivo_SeRechaza_YElActivoONingunoPasa()
    {
        var activo = await ClienteAsync();
        var inactivo = await ClienteAsync(activo: false);

        await RestriccionesOperativas.ExigirClienteActivoAsync(_db, activo.Id, "registrar una venta nueva");
        await RestriccionesOperativas.ExigirClienteActivoAsync(_db, null, "registrar una venta nueva");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirClienteActivoAsync(_db, inactivo.Id, "registrar una venta nueva"));
        Assert.Contains("inactivo", ex.Message);
    }

    [Fact]
    public async Task ProveedorInactivo_SeRechaza_YElActivoOInexistentePasa()
    {
        var activo = new Proveedor { Cuit = "30123456781", RazonSocial = "Proveedor activo sintético" };
        var inactivo = new Proveedor { Cuit = "20123456786", RazonSocial = "Proveedor inactivo sintético", Activo = false };
        _db.Proveedores.AddRange(activo, inactivo);
        await _db.SaveChangesAsync();

        await RestriccionesOperativas.ExigirProveedorActivoAsync(_db, activo.Id, "crearle una orden de compra");
        await RestriccionesOperativas.ExigirProveedorActivoAsync(_db, 999_999, "crearle una orden de compra");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirProveedorActivoAsync(_db, inactivo.Id, "crearle una orden de compra"));
        Assert.Equal("El proveedor está inactivo: no se puede crearle una orden de compra. Si corresponde, reactivalo desde su ficha.", ex.Message);
    }

    [Fact]
    public async Task ProductosInactivos_SeNombranHastaCinco()
    {
        var productos = await ProductosAsync(true, false, false, false, false, false, false);

        await RestriccionesOperativas.ExigirProductosActivosAsync(_db, new[] { productos[0].Id }, "registrar una venta nueva");
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirProductosActivosAsync(_db, productos.Select(p => p.Id), "registrar una venta nueva"));

        Assert.Contains("PRO-01, PRO-02, PRO-03, PRO-04, PRO-05 y 1 más", ex.Message);
        Assert.DoesNotContain("PRO-00", ex.Message);
    }

    [Fact]
    public async Task CondicionIvaPendiente_BloqueaFacturar_YLasDeterminadasNo()
    {
        var pendiente = await ClienteAsync(condicion: CondicionIvaCliente.PendienteDeterminar);
        foreach (var condicion in CondicionesIva.Elegibles)
            await RestriccionesOperativas.ExigirDatosParaFacturarAsync(_db, (await ClienteAsync(condicion: condicion)).Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirDatosParaFacturarAsync(_db, pendiente.Id));
        Assert.Contains("pendiente de determinar", ex.Message);
    }

    [Fact]
    public async Task DomicilioProvisional_BloqueaFacturar_YElMensajeDiceTodoLoQueFalta()
    {
        var sinDomicilio = await ClienteAsync();
        sinDomicilio.Domicilio = ValoresProvisionales.DomicilioCliente;
        var ambos = await ClienteAsync(condicion: CondicionIvaCliente.PendienteDeterminar);
        ambos.Domicilio = ValoresProvisionales.DomicilioCliente;
        await _db.SaveChangesAsync();

        var soloDomicilio = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirDatosParaFacturarAsync(_db, sinDomicilio.Id));
        var dos = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RestriccionesOperativas.ExigirDatosParaFacturarAsync(_db, ambos.Id));

        Assert.Contains("domicilio real", soloDomicilio.Message);
        Assert.DoesNotContain("IVA", soloDomicilio.Message);
        Assert.Contains("IVA", dos.Message);
        Assert.Contains("domicilio real", dos.Message);
    }

    private async Task<Venta> VentaAsync()
    {
        var cliente = await ClienteAsync();
        var venta = new Venta { ClienteId = cliente.Id, Numero = "V-RO-" + Guid.NewGuid().ToString("N")[..8], Estado = EstadoVenta.Presupuesto };
        _db.Ventas.Add(venta);
        await _db.SaveChangesAsync();
        return venta;
    }

    [Fact]
    public async Task Envio_ConDomicilioProvisional_NoSeGuarda()
    {
        var venta = await VentaAsync();
        _db.Add(new VentaEnvio { VentaId = venta.Id, Destinatario = "Destinatario", Domicilio = " sin domicilio " });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.SaveChangesAsync());

        Assert.Contains("provisional", ex.Message);
        _db.ChangeTracker.Clear();
        Assert.False(await _db.Set<VentaEnvio>().AnyAsync());
    }

    [Fact]
    public async Task Envio_CambiarElDomicilioAlProvisional_SeRechaza_YEditarOtroCampoNo()
    {
        var venta = await VentaAsync();
        var envio = new VentaEnvio { VentaId = venta.Id, Destinatario = "Destinatario", Domicilio = "Calle 2" };
        _db.Add(envio);
        await _db.SaveChangesAsync();

        envio.Transportista = "Transporte sintético";
        await _db.SaveChangesAsync();

        envio.Domicilio = ValoresProvisionales.DomicilioCliente;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _db.SaveChangesAsync());
    }

    [Fact]
    public void FormularioDeEnvio_RechazaElDomicilioProvisional()
    {
        var vm = new VentaEnvioViewModel { Destinatario = "Destinatario", Domicilio = "SIN DOMICILIO", TipoEnvio = TipoServicioVenta.EnvioCiudad };
        var errores = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(vm, new ValidationContext(vm), errores, validateAllProperties: true));
        Assert.Contains(errores, e => e.MemberNames.Contains(nameof(VentaEnvioViewModel.Domicilio)));

        vm.Domicilio = "Calle 3";
        errores.Clear();
        Assert.DoesNotContain(errores, e => e.MemberNames.Contains(nameof(VentaEnvioViewModel.Domicilio)));
    }
}
