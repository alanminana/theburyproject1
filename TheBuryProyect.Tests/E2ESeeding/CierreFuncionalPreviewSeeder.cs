using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.E2ESeeding
{
    /// <summary>
    /// Datos sintéticos de la previsualización de la tanda de cierre funcional (INV-UX-01, CFG-UX-01, VTA-UX-01 y CRE-UX-01),
    /// sobre el dataset de <see cref="GenericE2ESeeder"/> y <see cref="ClienteAptitudPunitorioE2ESeeder"/>. Idempotente (marca
    /// <see cref="Marcador"/>). Solo lo ejecuta <see cref="CierreFuncionalPreviewSeedRunner"/>, que exige una base <c>*_Preview</c>.
    /// </summary>
    public static class CierreFuncionalPreviewSeeder
    {
        public const string Marcador = "CFPREV";

        /// <summary>Producto con una unidad física y dos «sin número»: alta de unidades (INV-UX-01).</summary>
        public const string ProductoUnidades = "CFPREV-INV-01";

        /// <summary>Productos para los cambios: el que se devuelve vale lo mismo que <c>E2EGENERIC-05</c> (2.000).</summary>
        public static readonly (string Codigo, string Nombre, decimal Precio)[] ProductosCambio =
        {
            ("CFPREV-VTA-MAS", "Calefactor infrarrojo 2000 W", 3_200m),
            ("CFPREV-VTA-MENOS", "Caloventor de pie", 1_500m),
            ("CFPREV-VTA-IGUAL", "Calefactor a cuarzo", 2_000m),
        };

        public static async Task SembrarAsync(AppDbContext db)
        {
            var categoria = await db.Categorias.FirstAsync(c => c.Codigo == GenericE2ESeeder.Marcador);
            var marca = await db.Marcas.FirstAsync(m => m.Codigo == GenericE2ESeeder.Marcador);

            await SembrarUnidadesAsync(db, categoria.Id, marca.Id);
            await SembrarProductosCambioAsync(db, categoria.Id, marca.Id);
            await SembrarMedioEliminadoAsync(db);
            await SembrarCambiosAprobadosAsync(db, VentaCambios,
            [
                ("1", "Se lleva el calefactor infrarrojo (CFPREV-VTA-MAS, $ 3.200): paga la diferencia."),
                ("2", "Se lleva el caloventor (CFPREV-VTA-MENOS, $ 1.500): se le devuelve el saldo."),
                ("3", "Se lleva el calefactor a cuarzo (CFPREV-VTA-IGUAL, $ 2.000): no hay diferencia."),
            ]);
            await SembrarCambiosAprobadosAsync(db, VentaCambios2,
            [
                ("4", "Se lleva el calefactor infrarrojo (CFPREV-VTA-MAS, $ 3.200): paga la diferencia por transferencia."),
                ("5", "Se lleva el caloventor (CFPREV-VTA-MENOS, $ 1.500): el saldo queda en nota de crédito."),
            ]);
            await SembrarCreditosSinConfirmarAsync(db, categoria.Id, marca.Id);
        }

        /// <summary>Producto de las ventas a crédito sin confirmar (CRE-UX-01).</summary>
        public const string ProductoCredito = "CFPREV-CRE-TV";

        /// <summary>Venta que <see cref="CierreFuncionalPreviewSeedRunner.VencerConElServicioReal"/> vence con el servicio real.</summary>
        public const string VentaCreditoAVencer = "V-CFPREV-CRE-08";

        private enum CasoCredito { SinPlan, SinPlanConAutorizacion, PlanSinContrato, PlanConContrato, PlanConAnticipo, VentaCancelada, SinVenta }

        /// <summary>
        /// CRE-UX-01: una venta a crédito sin confirmar por caso de la página «Ventas a crédito sin confirmar», cada una con su cliente,
        /// con el plazo del dataset (7 días). Las de 10 o 12 días sin movimiento vencerían salvo que algo lo impida (contrato, anticipo);
        /// la de 3 días todavía no; la 09 además cerraría su autorización pendiente. La 08 es la que vence el servicio real. Las fechas de actividad se fijan con UPDATE porque
        /// SaveChanges sella UpdatedAt.
        /// </summary>
        private static async Task SembrarCreditosSinConfirmarAsync(AppDbContext db, int categoriaId, int marcaId)
        {
            (string N, string Documento, string Apellido, string Nombre, CasoCredito Caso, int Dias)[] casos =
            [
                ("01", "91000001", "Sosa", "Marta", CasoCredito.SinPlan, 10),
                ("02", "91000002", "Ríos", "Daniel", CasoCredito.PlanSinContrato, 10),
                ("03", "91000003", "Paz", "Lucía", CasoCredito.PlanConContrato, 10),
                ("04", "91000004", "Vera", "Hugo", CasoCredito.SinPlan, 3),
                ("05", "91000005", "Luna", "Carla", CasoCredito.PlanConAnticipo, 10),
                ("06", "91000006", "Benítez", "Raúl", CasoCredito.VentaCancelada, 10),
                ("07", "91000007", "Ortiz", "Elena", CasoCredito.SinVenta, 10),
                ("08", "91000008", "Molina", "Jorge", CasoCredito.SinPlan, 12),
                ("09", "91000009", "Acosta", "Silvia", CasoCredito.SinPlanConAutorizacion, 10),
            ];

            var producto = await db.Productos.FirstOrDefaultAsync(p => p.Codigo == ProductoCredito);
            if (producto is null)
            {
                producto = new Producto
                {
                    Codigo = ProductoCredito, Nombre = "Smart TV 50 pulgadas", CategoriaId = categoriaId, MarcaId = marcaId,
                    PrecioCompra = 300_000m, PrecioVenta = 600_000m, PorcentajeIVA = 21m, StockActual = 10m, UnidadMedida = "UN", Activo = true
                };
                db.Productos.Add(producto);
                await db.SaveChangesAsync();
            }

            // La venta a crédito real se prepara en la caja abierta de quien vende (la regla vieja la descartaba por eso).
            var apertura = await db.AperturasCaja.Where(a => !a.Cerrada && a.UsuarioApertura == "administrador").Select(a => (int?)a.Id).FirstOrDefaultAsync();
            var plantilla = await db.PlantillasContratoCredito.Select(p => (int?)p.Id).FirstOrDefaultAsync();
            const decimal total = 600_000m;
            var neto = Math.Round(total / 1.21m, 2, MidpointRounding.AwayFromZero);
            var iva = total - neto;

            foreach (var (n, documento, apellido, nombre, caso, dias) in casos)
            {
                var numeroCredito = $"CR-{Marcador}-{n}";
                if (await db.Creditos.IgnoreQueryFilters().AnyAsync(c => c.Numero == numeroCredito))
                    continue;

                var actividad = DateTime.UtcNow.AddDays(-dias);
                var cliente = new Cliente
                {
                    TipoDocumento = "DNI", NumeroDocumento = documento, Nombre = nombre, Apellido = apellido, Telefono = "3410000000",
                    Domicilio = "Calle de prueba 123", PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
                };
                db.Clientes.Add(cliente);
                await db.SaveChangesAsync();

                var conPlan = caso is CasoCredito.PlanSinContrato or CasoCredito.PlanConContrato or CasoCredito.PlanConAnticipo;
                var credito = new Credito
                {
                    ClienteId = cliente.Id, Numero = numeroCredito, FechaSolicitud = actividad,
                    Estado = conPlan ? EstadoCredito.Configurado : EstadoCredito.PendienteConfiguracion,
                    TasaInteres = 3m, MontoSolicitado = total, MontoAprobado = total, SaldoPendiente = total,
                    CantidadCuotas = conPlan ? 12 : 0, MontoCuota = 0m, TotalAPagar = 0m, FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1),
                    Modalidad = ModalidadCredito.PesosFijos,
                    Observaciones = caso == CasoCredito.SinVenta ? $"{Marcador}: crédito cargado aparte, sin venta" : null
                };
                db.Creditos.Add(credito);
                await db.SaveChangesAsync();

                if (caso != CasoCredito.SinVenta)
                {
                    var venta = new Venta
                    {
                        Numero = $"V-{Marcador}-CRE-{n}", ClienteId = cliente.Id, CreditoId = credito.Id, TipoPago = TipoPago.CreditoPersonal,
                        Estado = caso switch
                        {
                            CasoCredito.VentaCancelada => EstadoVenta.Cancelada,
                            _ when conPlan => EstadoVenta.Presupuesto,
                            _ => EstadoVenta.PendienteFinanciacion
                        },
                        FechaVenta = actividad, FechaConfiguracionCredito = conPlan ? actividad : null, AperturaCajaId = apertura,
                        FechaCancelacion = caso == CasoCredito.VentaCancelada ? actividad : null,
                        // Venta que pidió autorización y nadie la resolvió: al vencer, la autorización se cierra.
                        RequiereAutorizacion = caso == CasoCredito.SinPlanConAutorizacion,
                        EstadoAutorizacion = caso == CasoCredito.SinPlanConAutorizacion ? EstadoAutorizacionVenta.PendienteAutorizacion : EstadoAutorizacionVenta.NoRequiere,
                        FechaSolicitudAutorizacion = caso == CasoCredito.SinPlanConAutorizacion ? actividad : null,
                        MotivoCancelacion = caso == CasoCredito.VentaCancelada ? "El cliente desistió de la compra." : null,
                        Subtotal = neto, IVA = iva, Total = total,
                        Observaciones = $"{Marcador}: venta a crédito sin confirmar de la previsualización"
                    };
                    venta.Detalles.Add(new VentaDetalle
                    {
                        ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = total, Subtotal = total, PorcentajeIVA = 21m,
                        PrecioUnitarioNeto = neto, IVAUnitario = iva, SubtotalNeto = neto, SubtotalIVA = iva, SubtotalFinalNeto = neto,
                        SubtotalFinalIVA = iva, SubtotalFinal = total, CostoUnitarioAlMomento = producto.PrecioCompra,
                        CostoTotalAlMomento = producto.PrecioCompra, EnviarADomicilio = false
                    });
                    db.Ventas.Add(venta);
                    await db.SaveChangesAsync();

                    if (caso == CasoCredito.PlanConContrato && plantilla is { } plantillaId)
                        db.ContratosVentaCredito.Add(new ContratoVentaCredito
                        {
                            VentaId = venta.Id, CreditoId = credito.Id, ClienteId = cliente.Id, PlantillaContratoCreditoId = plantillaId,
                            NumeroContrato = $"CT-{Marcador}-{n}", NumeroPagare = $"PG-{Marcador}-{n}", UsuarioGeneracion = "administrador",
                            TextoContratoSnapshot = "Contrato de la previsualización", TextoPagareSnapshot = "Pagaré de la previsualización",
                            DatosSnapshotJson = "{}"
                        });
                    if (caso == CasoCredito.PlanConAnticipo && apertura is { } aperturaId)
                        db.MovimientosCaja.Add(new MovimientoCaja
                        {
                            AperturaCajaId = aperturaId, FechaMovimiento = actividad, Tipo = TipoMovimientoCaja.Ingreso,
                            Concepto = ConceptoMovimientoCaja.AnticipoCredito, Monto = 100_000m, TipoPago = TipoPago.Efectivo,
                            Descripcion = $"{Marcador}: anticipo del crédito {numeroCredito}", Usuario = "administrador", ReferenciaId = credito.Id
                        });
                    await db.SaveChangesAsync();
                    await db.Database.ExecuteSqlAsync($"UPDATE [Ventas] SET [CreatedAt] = {actividad}, [UpdatedAt] = NULL WHERE [Id] = {venta.Id}");
                }
                await db.Database.ExecuteSqlAsync($"UPDATE [Creditos] SET [CreatedAt] = {actividad}, [UpdatedAt] = NULL WHERE [Id] = {credito.Id}");
            }
        }

        /// <summary>Id del crédito de <see cref="VentaCreditoAVencer"/>.</summary>
        public static Task<int> CreditoAVencerIdAsync(AppDbContext db) =>
            db.Ventas.Where(v => v.Numero == VentaCreditoAVencer).Select(v => v.CreditoId!.Value).FirstAsync();

        /// <summary>Ventas en efectivo de calefactores (E2EGENERIC-05, $ 2.000) ya confirmadas, una unidad por cambio.</summary>
        public const string VentaCambios = "V-CFPREV-CAMBIOS";
        public const string VentaCambios2 = "V-CFPREV-CAMBIOS-2";

        /// <summary>
        /// VTA-UX-01: cambios por otro producto aprobados, de una unidad cada uno, listos para completar. La descripción dice qué se lleva el
        /// cliente: más caro (paga la diferencia), más barato (se le devuelve el saldo) o del mismo precio de hoy (sin dinero).
        /// </summary>
        private static async Task SembrarCambiosAprobadosAsync(AppDbContext db, string numeroVenta, (string N, string Descripcion)[] cambios)
        {
            if (await db.Ventas.AnyAsync(v => v.Numero == numeroVenta))
                return;

            var cliente = await db.Clientes.FirstAsync(c => c.NumeroDocumento == "90000001");
            var producto = await db.Productos.FirstAsync(p => p.Codigo == "E2EGENERIC-05");
            const decimal unitario = 2_000m;
            var cantidad = cambios.Length;
            var neto = Math.Round(unitario / 1.21m, 2, MidpointRounding.AwayFromZero);
            var iva = unitario - neto;
            var fecha = DateTime.UtcNow.AddDays(-5);

            var venta = new Venta
            {
                Numero = numeroVenta, ClienteId = cliente.Id, FechaVenta = fecha, FechaConfirmacion = fecha, Estado = EstadoVenta.Confirmada,
                TipoPago = TipoPago.Efectivo, Subtotal = neto * cantidad, IVA = iva * cantidad, Total = unitario * cantidad,
                Observaciones = $"{Marcador}: venta de la previsualización para probar los cambios"
            };
            venta.Detalles.Add(new VentaDetalle
            {
                ProductoId = producto.Id, Cantidad = cantidad, PrecioUnitario = unitario, Subtotal = unitario * cantidad, PorcentajeIVA = 21m,
                PrecioUnitarioNeto = neto, IVAUnitario = iva, SubtotalNeto = neto * cantidad, SubtotalIVA = iva * cantidad,
                SubtotalFinalNeto = neto * cantidad, SubtotalFinalIVA = iva * cantidad, SubtotalFinal = unitario * cantidad,
                CostoUnitarioAlMomento = producto.PrecioCompra, CostoTotalAlMomento = producto.PrecioCompra * cantidad, EnviarADomicilio = false
            });
            db.Ventas.Add(venta);
            await db.SaveChangesAsync();

            foreach (var (n, descripcion) in cambios)
            {
                var devolucion = new Devolucion
                {
                    NumeroDevolucion = $"DEV-{Marcador}-{n}", VentaId = venta.Id, ClienteId = cliente.Id, FechaDevolucion = DateTime.UtcNow.AddDays(-1),
                    Motivo = MotivoDevolucion.NoCumpleExpectativas, Descripcion = descripcion, Estado = EstadoDevolucion.Aprobada,
                    TipoResolucion = TipoResolucionDevolucion.CambioOtroProducto, TotalDevolucion = unitario, AprobadoPor = "admin",
                    FechaAprobacion = DateTime.UtcNow.AddDays(-1)
                };
                devolucion.Detalles.Add(new DevolucionDetalle
                {
                    ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = unitario, Subtotal = unitario, EstadoProducto = EstadoProductoDevuelto.Nuevo,
                    AccionRecomendada = AccionProducto.ReintegrarStock
                });
                db.Devoluciones.Add(devolucion);
            }
            await db.SaveChangesAsync();
        }

        private static async Task SembrarUnidadesAsync(AppDbContext db, int categoriaId, int marcaId)
        {
            if (await db.Productos.AnyAsync(p => p.Codigo == ProductoUnidades))
                return;

            var producto = new Producto
            {
                Codigo = ProductoUnidades, Nombre = "Heladera No Frost 360 L", CategoriaId = categoriaId, MarcaId = marcaId,
                PrecioCompra = 450_000m, PrecioVenta = 900_000m, PorcentajeIVA = 21m, StockActual = 3m, UnidadMedida = "UN", Activo = true
            };
            db.Productos.Add(producto);
            await db.SaveChangesAsync();
            db.ProductoUnidades.Add(new ProductoUnidad
            {
                ProductoId = producto.Id, CodigoInternoUnidad = $"{Marcador}-U-0001", NumeroSerie = "HNF-0001", Estado = EstadoUnidad.EnStock,
                UbicacionActual = "Depósito", Observaciones = $"{Marcador}: unidad sembrada"
            });
            await db.SaveChangesAsync();
        }

        private static async Task SembrarProductosCambioAsync(AppDbContext db, int categoriaId, int marcaId)
        {
            foreach (var (codigo, nombre, precio) in ProductosCambio)
            {
                if (await db.Productos.AnyAsync(p => p.Codigo == codigo))
                    continue;
                db.Productos.Add(new Producto
                {
                    Codigo = codigo, Nombre = nombre, CategoriaId = categoriaId, MarcaId = marcaId, PrecioCompra = precio / 2m,
                    PrecioVenta = precio, PorcentajeIVA = 21m, StockActual = 20m, UnidadMedida = "UN", Activo = true
                });
            }
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Tarjeta de débito eliminada con una tarjeta y dos planes, como la deja «Eliminar» (CFG-UX-01: volver a cargarla). No se
        /// toca si el tipo ya existe vivo.
        /// </summary>
        private static async Task SembrarMedioEliminadoAsync(AppDbContext db)
        {
            if (await db.ConfiguracionesPago.AnyAsync(c => c.TipoPago == TipoPago.TarjetaDebito))
                return;

            var medio = new ConfiguracionPago
            {
                TipoPago = TipoPago.TarjetaDebito, Nombre = "Tarjeta de débito", Descripcion = $"{Marcador}: eliminado para la previsualización",
                Activo = false, IsDeleted = true
            };
            db.ConfiguracionesPago.Add(medio);
            await db.SaveChangesAsync();
            var tarjeta = new ConfiguracionTarjeta
            {
                ConfiguracionPagoId = medio.Id, NombreTarjeta = "Maestro", TipoTarjeta = TipoTarjeta.Debito, Activa = false, IsDeleted = true,
                PermiteCuotas = true, CantidadMaximaCuotas = 3
            };
            db.ConfiguracionesTarjeta.Add(tarjeta);
            await db.SaveChangesAsync();
            db.ConfiguracionPagoPlanes.AddRange(
                new ConfiguracionPagoPlan { ConfiguracionPagoId = medio.Id, TipoPago = medio.TipoPago, CantidadCuotas = 1, AjustePorcentaje = -3m, Activo = false, IsDeleted = true },
                new ConfiguracionPagoPlan
                {
                    ConfiguracionPagoId = medio.Id, ConfiguracionTarjetaId = tarjeta.Id, TipoPago = medio.TipoPago, CantidadCuotas = 3,
                    AjustePorcentaje = 10m, Activo = false, IsDeleted = true
                });
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// CFG-UX-01 A: deja el recargo general de crédito personal sin configurar (NULL) para verlo en pantalla; mientras tanto
        /// no se puede armar un crédito personal. <see cref="RestaurarRecargoGeneralAsync"/> lo vuelve al valor del dataset (0).
        /// </summary>
        public static async Task RecargoGeneralSinConfigurarAsync(AppDbContext db) => await FijarRecargoGeneralAsync(db, null);

        public static async Task RestaurarRecargoGeneralAsync(AppDbContext db) => await FijarRecargoGeneralAsync(db, 0m);

        /// <summary>Cuenta SuperAdmin de QA; solo existe en la base de la previsualización. La clave la da quien siembra: no se versiona.</summary>
        public const string UsuarioQa = "qacierre";

        public static async Task SembrarUsuarioQaAsync(AppDbContext db, string clave)
        {
            if (string.IsNullOrWhiteSpace(clave) || clave.Length < 12)
                throw new ArgumentException("La clave de la cuenta de QA debe tener al menos 12 caracteres.", nameof(clave));
            if (await db.Users.AnyAsync(u => u.UserName == UsuarioQa))
                return;

            var rol = await db.Roles.FirstAsync(r => r.Name == "SuperAdmin");
            var usuario = new ApplicationUser
            {
                UserName = UsuarioQa, NormalizedUserName = UsuarioQa.ToUpperInvariant(), Email = $"{UsuarioQa}@example.invalid",
                NormalizedEmail = $"{UsuarioQa}@example.invalid".ToUpperInvariant(), EmailConfirmed = true, Nombre = "QA", Apellido = "Cierre funcional",
                SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString(), Activo = true
            };
            usuario.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(usuario, clave);
            db.Users.Add(usuario);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = usuario.Id, RoleId = rol.Id });
            await db.SaveChangesAsync();
        }

        private static async Task FijarRecargoGeneralAsync(AppDbContext db, decimal? valor)
        {
            var medio = await db.ConfiguracionesPago.FirstAsync(c => c.TipoPago == TipoPago.CreditoPersonal && !c.IsDeleted);
            medio.TasaInteresMensualCreditoPersonal = valor;
            await db.SaveChangesAsync();
        }
    }
}
