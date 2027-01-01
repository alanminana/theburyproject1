using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    public class ContratoVentaCreditoService : IContratoVentaCreditoService
    {
        private readonly AppDbContext _context;
        private readonly IFinancialCalculationService _financialService;
        private readonly IConfiguracionPagoService _configuracionPagoService;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<ContratoVentaCreditoService> _logger;
        private readonly IDocumentoService? _documentoService;
        private readonly IDocumentoNumeracionService? _numeracion;
        private readonly IRelojComercial _reloj;

        private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
        {
            WriteIndented = false
        };

        private readonly VentaNumberGenerator? _generadorNumerosVenta;

        // SEG-002: quién invalida un contrato con documentos firmados (permiso «Regenerar firmados») y dónde queda la auditoría.
        private readonly ICurrentUserService? _usuarioActual;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public ContratoVentaCreditoService(
            AppDbContext context,
            IFinancialCalculationService financialService,
            IConfiguracionPagoService configuracionPagoService,
            IWebHostEnvironment environment,
            ILogger<ContratoVentaCreditoService> logger,
            IDocumentoService? documentoService = null,
            IDocumentoNumeracionService? numeracion = null,
            IRelojComercial? reloj = null,
            VentaNumberGenerator? generadorNumerosVenta = null,
            TheBuryProject.Services.Moneda.ICriteriosDolares? criterios = null,
            ICurrentUserService? usuarioActual = null,
            ISeguridadAuditoriaService? auditoria = null)
        {
            _criterios = criterios;
            _usuarioActual = usuarioActual;
            _auditoria = auditoria;
            _generadorNumerosVenta = generadorNumerosVenta;
            _context = context;
            _financialService = financialService;
            _configuracionPagoService = configuracionPagoService;
            _environment = environment;
            _logger = logger;
            _documentoService = documentoService;
            _numeracion = numeracion;
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        public const string MotivoContratoDolares =
            "El contrato y el pagaré de un crédito en dólares no pueden generarse: sus cláusulas no están aprobadas (C-12). En el laboratorio hay una vista previa de prueba, sin validez legal.";

        public const string MotivoContratoDolaresSinMotor =
            "El contrato de un crédito en dólares se emite con el sistema documental (sus plantillas tienen la sección en dólares); el formato anterior solo conoce pesos.";

        public const string MotivoContratoDolaresSinDocumentos =
            "No se emitió el contrato ni el pagaré de este crédito en dólares: las reglas de «contrato de crédito» deben aplicar a créditos en dólares y sus plantillas tener la sección {{#credito.enDolares}} (Configuración → Documentos).";

        private readonly TheBuryProject.Services.Moneda.ICriteriosDolares? _criterios;

        public async Task<ContratoVentaCreditoValidacionResult> ValidarDatosParaGenerarAsync(int ventaId)
        {
            var result = new ContratoVentaCreditoValidacionResult();
            await CargarDatosValidadosAsync(ventaId, result);
            return result;
        }

        public ContratoVentaCreditoValidacionResult ValidarDatosClienteParaContrato(Cliente? cliente)
        {
            var result = new ContratoVentaCreditoValidacionResult { ClienteId = cliente?.Id };
            ValidarCliente(cliente, result);
            return result;
        }

        public async Task<ContratoVentaCredito> GenerarAsync(int ventaId, string usuario)
        {
            if (string.IsNullOrWhiteSpace(usuario))
                throw new InvalidOperationException("El usuario de generación es requerido.");

            var existente = await ObtenerContratoPorVentaAsync(ventaId);
            if (existente != null && !await FaltanDocumentosDolaresAsync(existente))
                return existente;

            // La emisión de los documentos (contrato, pagaré, lo que digan las reglas) pasa por el motor
            // documental, y el registro legado + los documentos se guardan en una sola transacción: si un
            // documento obligatorio no puede generarse, no queda un contrato a medias.
            // H-01: la renumeración de la venta y la emisión del contrato se guardan juntas aunque no haya motor documental.
            var transaccionPropia = _context.Database.CurrentTransaction == null;
            await using var tx = transaccionPropia ? await _context.Database.BeginTransactionAsync() : null;

            // Revisión de Codex (etapa 2): las condiciones se leen con el crédito y la venta bloqueados, en el mismo orden que configurar y
            // confirmar (Crédito -> Venta). Sin los locks, una reconfiguración simultánea podía guardar el plan nuevo sin encontrar todavía el
            // contrato que invalidar, y este se generaba con el plan anterior.
            var creditoIdVenta = await _context.Ventas.AsNoTracking()
                .Where(v => v.Id == ventaId)
                .Select(v => v.CreditoId)
                .FirstOrDefaultAsync();
            if (creditoIdVenta is { } creditoIdBloqueo)
                await CreditoConcurrencia.BloquearAsync(_context, creditoIdBloqueo);
            await VentaConcurrencia.BloquearYObtenerEstadoAsync(_context, ventaId);

            existente = await _context.ContratosVentaCredito.ConCreditosEnDolares()
                .FirstOrDefaultAsync(c => c.VentaId == ventaId);
            if (existente != null)
            {
                if (!await FaltanDocumentosDolaresAsync(existente))
                    return existente;   // otro pedido lo generó mientras se esperaba el lock

                // Revisión de Codex (etapa 2): a un contrato en dólares le cancelaron el contrato o el pagaré del motor documental (es su
                // única versión imprimible). Ya no sirve para confirmar: se invalida con sus documentos y se emite uno nuevo completo.
                await ContratoVentaCreditoInvalidacion.InvalidarAsync(_context, existente, usuario.Trim(), _reloj.AhoraUtc,
                    $"Contrato {existente.NumeroContrato} regenerado: le faltaba el contrato o el pagaré vigente.", _usuarioActual, _auditoria);
                await _context.SaveChangesAsync();
                _logger.LogWarning(
                    "Contrato {NumeroContrato} de la venta {VentaId} invalidado al regenerar: le faltaba un documento vigente",
                    existente.NumeroContrato, ventaId);
            }

            var validacion = new ContratoVentaCreditoValidacionResult();
            var datos = await CargarDatosValidadosAsync(ventaId, validacion);
            if (datos == null || !validacion.EsValido)
                throw new ContratoVentaCreditoValidacionException(validacion.Errores, validacion.Faltas);

            // H-01: la venta nacida como cotización («COT-…») recibe su número «VTA-…» ANTES de emitir el contrato y el
            // pagaré, que copian el número de la venta como instantánea; si no, quedarían impresos con el COT- viejo.
            if (_generadorNumerosVenta != null)
            {
                var ventaRastreada = await _context.Ventas.FirstOrDefaultAsync(v => v.Id == datos.Venta.Id);
                if (ventaRastreada != null && await _generadorNumerosVenta.AsegurarNumeroDeVentaAsync(ventaRastreada))
                {
                    await _context.SaveChangesAsync();
                    datos.Venta.Numero = ventaRastreada.Numero;
                    datos.Venta.NumeroOrigen = ventaRastreada.NumeroOrigen;
                }
            }

            var (numeroContrato, numeroPagare) = await ObtenerNumerosAsync();
            var fechaEmision = _reloj.AhoraUtc;
            var snapshot = ConstruirSnapshot(datos, numeroContrato, numeroPagare, fechaEmision, usuario.Trim());

            var contrato = new ContratoVentaCredito
            {
                VentaId = datos.Venta.Id,
                CreditoId = datos.Credito.Id,
                ClienteId = datos.Cliente.Id,
                PlantillaContratoCreditoId = datos.Plantilla.Id,
                NumeroContrato = numeroContrato,
                NumeroPagare = numeroPagare,
                FechaGeneracionUtc = fechaEmision,
                UsuarioGeneracion = usuario.Trim(),
                EstadoDocumento = EstadoDocumento.Pendiente,
                TextoContratoSnapshot = datos.Plantilla.TextoContrato,
                TextoPagareSnapshot = datos.Plantilla.TextoPagare,
                DatosSnapshotJson = JsonSerializer.Serialize(snapshot, SnapshotJsonOptions)
            };

            _context.ContratosVentaCredito.Add(contrato);

            try
            {
                await _context.SaveChangesAsync();

                if (_documentoService != null)
                    await EmitirDocumentosAsync(datos, snapshot, numeroContrato, numeroPagare, usuario.Trim());

                if (tx != null)
                    await tx.CommitAsync();
            }
            catch (DbUpdateException ex) when (EsViolacionIndiceUnicoVentaId(ex))
            {
                _context.Entry(contrato).State = EntityState.Detached;

                // Carrera real (dos requests concurrentes pasaron el "existente == null" de
                // arriba antes de que cualquiera confirmara): el índice único
                // IX_ContratosVentaCredito_VentaId (IsDeleted = 0) rechaza esta segunda
                // inserción. La otra ya generó el contrato válido — se devuelve ese en vez de
                // propagar el error de SQL. El filtro del catch (no un catch genérico) es
                // deliberado: cualquier otro DbUpdateException (FK rota, columna truncada,
                // conexión caída, etc.) debe seguir propagándose sin disfrazarse de carrera.
                var ganador = await ObtenerContratoPorVentaAsync(ventaId);
                if (ganador != null)
                    return ganador;

                throw;
            }
            catch
            {
                // Falló la emisión documental (obligatoria) o el guardado: se deshace el contrato legado
                // junto con cualquier documento ya agregado, y se suelta lo que quedó en el tracker.
                if (_context.Entry(contrato).State == EntityState.Added)
                    _context.Entry(contrato).State = EntityState.Detached;
                if (tx != null)
                    await tx.RollbackAsync(CancellationToken.None);
                throw;
            }

            _logger.LogInformation(
                "Contrato de venta crédito {NumeroContrato} preparado para venta {VentaId} por {Usuario}",
                contrato.NumeroContrato,
                ventaId,
                usuario);

            return contrato;
        }

        public async Task<ContratoVentaCredito> GenerarPdfAsync(int ventaId, string usuario)
        {
            await GenerarAsync(ventaId, usuario);

            var contrato = await _context.ContratosVentaCredito.ConCreditosEnDolares()
                .Include(c => c.Venta)
                .Include(c => c.Credito)
                .Include(c => c.Cliente)
                .Include(c => c.PlantillaContratoCredito)
                .FirstOrDefaultAsync(c => c.VentaId == ventaId)
                ?? throw new InvalidOperationException("No se pudo obtener el contrato generado.");

            if (!string.IsNullOrWhiteSpace(contrato.RutaArchivo))
            {
                var rutaExistente = ResolverRutaContrato(contrato.RutaArchivo);
                if (File.Exists(rutaExistente))
                    return contrato;
            }

            // Si el motor emitió el pagaré y el contrato en formato administrativo, el archivo del contrato ES esa impresión
            // combinada (pagaré + contrato, en el orden del paquete): una sola fuente, sin recalcular nada.
            var idsAdministrativos = await ObtenerIdsDocumentosAdministrativosAsync(contrato.VentaId);
            byte[] pdfBytes;
            if (idsAdministrativos.Count > 0 && _documentoService != null)
            {
                pdfBytes = (await _documentoService.VerPdfAsync(idsAdministrativos)).Contenido;
            }
            else
            {
                var textosDocumentales = await ObtenerTextosDocumentalesAsync(contrato.VentaId);
                pdfBytes = GenerarPdfBytes(contrato, textosDocumentales.Contrato, textosDocumentales.Pagare);
            }
            var nombreArchivo = $"{SanitizeFileName(contrato.NumeroContrato)}.pdf";
            var rutaRelativa = Path.Combine(
                "App_Data",
                "contratos-venta-credito",
                contrato.VentaId.ToString(),
                nombreArchivo);
            var rutaCompleta = ResolverRutaContrato(rutaRelativa);
            var directorio = Path.GetDirectoryName(rutaCompleta);
            if (!string.IsNullOrWhiteSpace(directorio))
                Directory.CreateDirectory(directorio);

            await File.WriteAllBytesAsync(rutaCompleta, pdfBytes);

            contrato.RutaArchivo = rutaRelativa.Replace('\\', '/');
            contrato.NombreArchivo = nombreArchivo;
            contrato.ContentHash = CalcularSha256(pdfBytes);
            contrato.EstadoDocumento = EstadoDocumento.Verificado;

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "PDF de contrato {NumeroContrato} generado para venta {VentaId} en {Ruta}",
                contrato.NumeroContrato,
                ventaId,
                contrato.RutaArchivo);

            return contrato;
        }

        public async Task<ContratoVentaCreditoPdfArchivo?> ObtenerPdfAsync(int ventaId)
        {
            var contrato = await ObtenerContratoPorVentaAsync(ventaId);
            if (contrato == null || string.IsNullOrWhiteSpace(contrato.RutaArchivo))
                return null;

            var rutaCompleta = ResolverRutaContrato(contrato.RutaArchivo);
            if (!File.Exists(rutaCompleta))
                return null;

            return new ContratoVentaCreditoPdfArchivo
            {
                NombreArchivo = contrato.NombreArchivo ?? $"{SanitizeFileName(contrato.NumeroContrato)}.pdf",
                Contenido = await File.ReadAllBytesAsync(rutaCompleta)
            };
        }

        public async Task<bool> ExisteContratoGeneradoAsync(int ventaId)
        {
            var contrato = await _context.ContratosVentaCredito.ConCreditosEnDolares()
                .AsNoTracking()
                .FirstOrDefaultAsync(c =>
                    c.VentaId == ventaId &&
                    c.EstadoDocumento == EstadoDocumento.Verificado &&
                    c.RutaArchivo != null &&
                    c.RutaArchivo != string.Empty);

            if (contrato == null)
                return false;

            // Revisión de Codex (etapa 2, E-04): un contrato en dólares al que le cancelaron el contrato o el pagaré no habilita confirmar,
            // aunque su PDF siga en disco: hay que volver a generarlo.
            return File.Exists(ResolverRutaContrato(contrato.RutaArchivo!)) && !await FaltanDocumentosDolaresAsync(contrato);
        }

        /// <summary>
        /// Etapa 2 (C-12): true si <paramref name="contrato"/> es de un crédito en dólares y le falta el contrato o el pagaré vigente del motor
        /// documental (cancelado, por ejemplo). Un crédito en pesos conserva su texto propio en el registro y no depende de esos documentos.
        /// </summary>
        private async Task<bool> FaltanDocumentosDolaresAsync(ContratoVentaCredito contrato)
        {
            var enDolares = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(c => c.Id == contrato.CreditoId && c.Modalidad == ModalidadCredito.Dolares);
            if (!enDolares)
                return false;
            var (textoContrato, textoPagare) = await ObtenerTextosDocumentalesAsync(contrato.VentaId);
            return textoContrato is null || textoPagare is null;
        }

        public async Task<bool> ExistePlantillaActivaAsync()
            => await ObtenerPlantillaActivaAsync() != null;

        public async Task<ContratoVentaCredito?> ObtenerContratoPorVentaAsync(int ventaId)
        {
            return await _context.ContratosVentaCredito.ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.PlantillaContratoCredito)
                .Include(c => c.Venta)
                .Include(c => c.Credito)
                .Include(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.VentaId == ventaId);
        }

        public async Task<ContratoVentaCredito?> ObtenerContratoPorCreditoAsync(int creditoId)
        {
            return await _context.ContratosVentaCredito.ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.PlantillaContratoCredito)
                .Include(c => c.Venta)
                .Include(c => c.Credito)
                .Include(c => c.Cliente)
                .FirstOrDefaultAsync(c => c.CreditoId == creditoId);
        }

        private async Task<DatosContratoContexto?> CargarDatosValidadosAsync(
            int ventaId,
            ContratoVentaCreditoValidacionResult result)
        {
            // Etapa 2 (C-12): donde el criterio está abierto (laboratorio, o resuelto) el contrato de un crédito en dólares se emite en dólares.
            var creditoIdVenta = await _context.Ventas.AsNoTracking().Where(v => v.Id == ventaId && !v.IsDeleted).Select(v => v.CreditoId).FirstOrDefaultAsync();
            var enDolares = creditoIdVenta is int idCreditoVenta && await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(c => c.Id == idCreditoVenta && c.Modalidad == ModalidadCredito.Dolares);
            if (enDolares && !DocumentoContextoBuilder.DocumentosEnDolaresHabilitados(_criterios))
            {
                // Fase 4.5: sin esta comprobación el filtro SoloPesosFijos ocultaría el crédito y el motivo sería un engañoso «la venta no tiene crédito».
                result.Errores.Add(MotivoContratoDolares);
                result.CreditoEnDolaresId = creditoIdVenta;
                return null;
            }
            if (enDolares && _documentoService is null)
            {
                result.Errores.Add(MotivoContratoDolaresSinMotor);
                return null;
            }

            var venta = await (enDolares ? _context.Ventas.ConCreditosEnDolares() : _context.Ventas)
                .AsNoTracking()
                .Include(v => v.Cliente)
                .Include(v => v.Credito).ThenInclude(c => c!.Garante).ThenInclude(g => g!.GaranteCliente)
                .Include(v => v.Credito).ThenInclude(c => c!.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                .Include(v => v.Detalles.Where(d => !d.IsDeleted)).ThenInclude(d => d.Producto)
                .Include(v => v.AperturaCaja).ThenInclude(a => a!.Caja)
                .Include(v => v.VendedorUser)
                .FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);

            if (venta == null)
            {
                result.Errores.Add("Venta no encontrada.");
                return null;
            }

            result.ClienteId = venta.ClienteId;

            ValidarVenta(venta, result);
            ValidarCliente(venta.Cliente, result);

            if (venta.Credito == null)
            {
                result.Errores.Add("La venta no tiene crédito asociado.");
                return null;
            }

            var credito = venta.Credito;
            ValidarCredito(credito, result);
            ValidarGaranteSiCorresponde(credito, result);

            var plantilla = await ObtenerPlantillaActivaAsync();
            if (plantilla == null)
            {
                result.AgregarFalta("No existe una plantilla activa y vigente para contrato de crédito.", FaltaConfiguracion.PlantillaContrato);
                return null;
            }

            // El interés por mora es único: sale de la configuración de punitorios vigente (la que devenga la deuda real),
            // no de Configuración → Mora ni de la plantilla. 0 % es válido; sin configuración activa no se emite.
            var interesMora = await InteresMoraContractual.ResolverAsync(_context, _reloj);
            if (!interesMora.Disponible)
                result.AgregarFalta(InteresMoraContractual.ErrorNoDisponible, FaltaConfiguracion.RecargoAtraso);

            ValidarPlantilla(plantilla, interesMora, result);

            var planCuotas = await ConstruirPlanCuotasAsync(venta, credito, result);
            if (!planCuotas.Any())
                result.Errores.Add("El crédito debe tener un plan de cuotas con fechas de vencimiento.");

            return new DatosContratoContexto
            {
                Venta = venta,
                Credito = credito,
                Cliente = venta.Cliente!, // ValidarCliente ya registró el error si es null
                Plantilla = plantilla,
                InteresMora = interesMora,
                PlanCuotas = planCuotas
            };
        }

        private async Task<PlantillaContratoCredito?> ObtenerPlantillaActivaAsync()
        {
            // Vigencia por día comercial (Argentina), no por el día UTC: a partir de las 21:00 el día UTC
            // ya cambió y activaría/vencería la plantilla un día antes.
            return await _context.PlantillasContratoCredito
                .AsNoTracking()
                .EnUsoAl(_reloj.InicioDiaComercial)
                .FirstOrDefaultAsync();
        }

        private static void ValidarVenta(Venta venta, ContratoVentaCreditoValidacionResult result)
        {
            if (venta.TipoPago != TipoPago.CreditoPersonal)
                result.Errores.Add("La venta debe ser de tipo Crédito Personal.");

            if (string.IsNullOrWhiteSpace(venta.Numero))
                result.Errores.Add("La venta no tiene número.");

            if (venta.ClienteId <= 0)
                result.Errores.Add("La venta no tiene cliente asociado.");

            if (venta.Total <= 0)
                result.Errores.Add("El total de la venta debe ser mayor a cero.");

            if (!venta.Detalles.Any(d => !d.IsDeleted))
                result.Errores.Add("La venta debe tener productos.");
        }

        private static void ValidarCliente(Cliente? cliente, ContratoVentaCreditoValidacionResult result)
        {
            if (cliente == null)
            {
                result.Errores.Add("La venta no tiene cliente asociado.");
                return;
            }

            AgregarSiVacio(cliente.Nombre, "El cliente debe tener nombre.", result);
            AgregarSiVacio(cliente.Apellido, "El cliente debe tener apellido.", result);
            AgregarSiVacio(cliente.TipoDocumento, "El cliente debe tener tipo de documento.", result);
            AgregarSiVacio(cliente.NumeroDocumento, "El cliente debe tener número de documento.", result);
            AgregarSiVacio(cliente.Domicilio, "El cliente debe tener domicilio.", result);
            // DEC-10: «SIN DOMICILIO» es provisional; el contrato y el pagaré exigen el domicilio real.
            if (CalidadDatos.RestriccionesOperativas.MotivoDomicilioProvisional(cliente.Domicilio, "emitir el contrato y el pagaré") is { } motivoDomicilio)
                result.Errores.Add(motivoDomicilio);
            AgregarSiVacio(cliente.Localidad, "El cliente debe tener localidad.", result);
            AgregarSiVacio(cliente.Telefono, "El cliente debe tener teléfono.", result);
        }

        private static void ValidarCredito(Credito credito, ContratoVentaCreditoValidacionResult result)
        {
            AgregarSiVacio(credito.Numero, "El crédito debe tener número.", result);

            if (credito.CantidadCuotas <= 0)
                result.Errores.Add("El crédito debe tener cantidad de cuotas mayor a cero.");

            if (credito.MontoAprobado <= 0)
                result.Errores.Add("El monto financiado del crédito debe ser mayor a cero.");

            if (!credito.FechaPrimeraCuota.HasValue)
                result.Errores.Add("El crédito debe tener fecha de primera cuota.");

            if (credito.TasaInteres < 0)
                result.Errores.Add(
                    "El recargo del crédito es negativo. " +
                    "Revisá el recargo general en Configuración → Créditos y mora → Crédito personal antes de generar el contrato.");
        }

        private static void ValidarGaranteSiCorresponde(Credito credito, ContratoVentaCreditoValidacionResult result)
        {
            if (!credito.RequiereGarante)
                return;

            if (credito.Garante == null)
            {
                result.Errores.Add("El crédito requiere garante y no tiene garante asociado.");
                return;
            }

            var garante = credito.Garante;
            var garanteCliente = garante.GaranteCliente;
            var nombre = garanteCliente?.ToDisplayName() ?? garante.ToDisplayName();
            var documento = garanteCliente?.NumeroDocumento ?? garante.NumeroDocumento;
            var domicilio = garanteCliente?.Domicilio ?? garante.Domicilio;

            AgregarSiVacio(nombre, "El garante debe tener nombre completo.", result);
            AgregarSiVacio(documento, "El garante debe tener número de documento.", result);
            AgregarSiVacio(domicilio, "El garante debe tener domicilio.", result);
        }

        private static readonly string[] VariablesInteresDiarioAntiguas =
            { "INTERES_MORA", "empresa.interesMoraDiario", "contrato.interesMoraDiario" };

        private static void ValidarPlantilla(
            PlantillaContratoCredito plantilla,
            InteresMoraContractual interesMora,
            ContratoVentaCreditoValidacionResult result)
        {
            // Quién vende, dónde se firma y la jurisdicción se cargan en «Datos de la empresa», que los copia a la plantilla vigente.
            AgregarSiVacio(plantilla.NombreVendedor, "La plantilla debe tener nombre de vendedor.", result, FaltaConfiguracion.DatosEmpresa);
            AgregarSiVacio(plantilla.DomicilioVendedor, "La plantilla debe tener domicilio de vendedor.", result, FaltaConfiguracion.DatosEmpresa);
            AgregarSiVacio(plantilla.CiudadFirma, "La plantilla debe tener ciudad de firma.", result, FaltaConfiguracion.DatosEmpresa);
            AgregarSiVacio(plantilla.Jurisdiccion, "La plantilla debe tener jurisdicción.", result, FaltaConfiguracion.DatosEmpresa);
            AgregarSiVacio(plantilla.TextoContrato, "La plantilla debe tener texto de contrato.", result, FaltaConfiguracion.PlantillaContrato);
            AgregarSiVacio(plantilla.TextoPagare, "La plantilla debe tener texto de pagaré.", result, FaltaConfiguracion.PlantillaContrato);

            // El interés por mora ya no se valida contra la plantilla (0 % es válido). Una plantilla que todavía imprime un
            // «interés diario» solo es coherente con un punitorio del 0 %: con una tasa positiva hay que usar {{INTERES_MORA_TEXTO}}.
            if (interesMora.Disponible && !interesMora.EsCero
                && InteresMoraContractual.VariablesDeInteresUsadasEn(plantilla.TextoContrato + " " + plantilla.TextoPagare)
                    .Any(v => VariablesInteresDiarioAntiguas.Contains(v, StringComparer.OrdinalIgnoreCase)))
            {
                result.AgregarFalta("El texto de la plantilla expresa el interés por mora como porcentaje diario, que no coincide con el punitorio vigente. " +
                                    "Reemplazá la variable por {{INTERES_MORA_TEXTO}}.", FaltaConfiguracion.PlantillaContrato);
            }
        }

        private async Task<List<CuotaContratoSnapshot>> ConstruirPlanCuotasAsync(
            Venta venta,
            Credito credito,
            ContratoVentaCreditoValidacionResult result)
        {
            // Las cuotas eliminadas pertenecen a una configuración anterior y no deben
            // impedir que el contrato proyecte el plan vigente recién configurado.
            if (credito.Cuotas.Any(c => !c.IsDeleted))
            {
                // CSR-ML4 — Fase 4: crédito con cuotas persistidas. Se usan tal cual (histórico
                // ya cerrado): no se recalcula ni se vuelve a resolver la configuración vigente.
                var enDolares = credito.Modalidad == ModalidadCredito.Dolares;
                var cuotasPersistidas = credito.Cuotas
                    .Where(c => !c.IsDeleted)
                    .OrderBy(c => c.NumeroCuota)
                    .Select(c => new CuotaContratoSnapshot
                    {
                        NumeroCuota = c.NumeroCuota,
                        // Etapa 2 (C-12): la deuda de un crédito en dólares son sus importes en dólares, no el equivalente en pesos congelado.
                        MontoCapital = enDolares ? c.MontoCapitalUsd ?? 0m : c.MontoCapital,
                        MontoInteres = enDolares ? c.MontoInteresUsd ?? 0m : c.MontoInteres,
                        MontoGastos = enDolares ? c.MontoGastosUsd ?? 0m : 0m,
                        MontoTotal = enDolares ? c.MontoTotalUsd ?? 0m : c.MontoTotal,
                        FechaVencimiento = c.FechaVencimiento
                    })
                    .ToList();

                if (cuotasPersistidas.Any(c => c.FechaVencimiento == default))
                    result.Errores.Add("Todas las cuotas del crédito deben tener fecha de vencimiento.");

                return cuotasPersistidas;
            }

            // Crédito sin cuotas persistidas todavía: proyección del plan (mismo cálculo canónico que
            // VentaService.GenerarCuotasCreditoAsync) para que el contrato nunca muestre un importe distinto al que luego se persiste.
            var proyectado = await new PlanCuotasProyector(_financialService, _configuracionPagoService).ObtenerPlanAsync(venta, credito);
            return proyectado
                .Select(c => new CuotaContratoSnapshot
                {
                    NumeroCuota = c.Numero,
                    MontoCapital = c.Capital,
                    MontoInteres = c.Interes,
                    MontoGastos = c.Gastos,
                    MontoTotal = c.Total,
                    FechaVencimiento = c.Vencimiento
                })
                .ToList();
        }

        private static ContratoVentaCreditoSnapshot ConstruirSnapshot(
            DatosContratoContexto datos,
            string numeroContrato,
            string numeroPagare,
            DateTime fechaEmision,
            string usuario)
        {
            var cliente = datos.Cliente;
            var credito = datos.Credito;
            var garante = credito.Garante;
            var garanteCliente = garante?.GaranteCliente;
            var montoCuota = datos.PlanCuotas.FirstOrDefault()?.MontoTotal ?? credito.MontoCuota;
            var totalAPagar = datos.PlanCuotas.Sum(c => c.MontoTotal);
            var primeraCuota = datos.PlanCuotas.OrderBy(c => c.NumeroCuota).First();

            return new ContratoVentaCreditoSnapshot
            {
                Vendedor = new VendedorSnapshot
                {
                    Nombre = datos.Plantilla.NombreVendedor,
                    Domicilio = datos.Plantilla.DomicilioVendedor,
                    DNI = datos.Plantilla.DniVendedor,
                    TipoDocumento = datos.Plantilla.DniVendedor == null ? null : datos.Plantilla.TipoDocumentoVendedor,
                    CUIT = datos.Plantilla.CuitVendedor,
                    CiudadFirma = datos.Plantilla.CiudadFirma,
                    Jurisdiccion = datos.Plantilla.Jurisdiccion,
                    InteresMoraDiarioPorcentaje = datos.InteresMora.EquivalenteDiarioExacto
                        ?? (datos.InteresMora.Disponible ? Math.Round(datos.InteresMora.Porcentaje / datos.InteresMora.PeriodoDias, 4) : 0m),
                    InteresMoraTexto = datos.InteresMora.Texto,
                    PunitorioPorcentaje = datos.InteresMora.Disponible ? datos.InteresMora.Porcentaje : null,
                    PunitorioPeriodoDias = datos.InteresMora.Disponible ? datos.InteresMora.PeriodoDias : null,
                    PunitorioDiasGracia = datos.InteresMora.Disponible ? datos.InteresMora.DiasGracia : null
                },
                Comprador = new CompradorSnapshot
                {
                    NombreCompleto = cliente.ToDisplayName(),
                    DNI = cliente.NumeroDocumento,
                    TipoDocumento = cliente.TipoDocumento,
                    CUITCUIL = CuilHelper.Efectivo(cliente.TipoDocumento, cliente.NumeroDocumento, cliente.CuilCuit),
                    Domicilio = cliente.Domicilio,
                    Localidad = cliente.Localidad ?? string.Empty,
                    Telefono = TelefonoCliente.Completo(cliente.CodigoArea, cliente.Telefono)
                },
                Garante = garante == null
                    ? null
                    : new GaranteSnapshot
                    {
                        NombreCompleto = garanteCliente?.ToDisplayName() ?? garante.ToDisplayName(),
                        DNI = garanteCliente?.NumeroDocumento ?? garante.NumeroDocumento ?? string.Empty,
                        TipoDocumento = garanteCliente != null ? garanteCliente.TipoDocumento : garante.TipoDocumento,
                        Domicilio = garanteCliente?.Domicilio ?? garante.Domicilio ?? string.Empty,
                        Relacion = garante.Relacion
                    },
                Venta = new VentaSnapshot
                {
                    Numero = datos.Venta.Numero,
                    Fecha = datos.Venta.FechaVenta,
                    Total = datos.Venta.Total,
                    ConDescuentos = datos.Venta.Descuento != 0m
                        || datos.Venta.Detalles.Any(d => !d.IsDeleted && (d.Descuento != 0m || d.DescuentoGeneralProrrateado != 0m)),
                    Productos = datos.Venta.Detalles
                        .Where(d => !d.IsDeleted)
                        .OrderBy(d => d.Id)
                        .Select(d => new ProductoVentaSnapshot
                        {
                            // Identidad histórica del producto (snapshot → relación viva legacy → Producto #id). Micro-lote 5.
                            Codigo = VentaDetalleProductoSnapshot.ResolverCodigo(d) ?? string.Empty,
                            Nombre = VentaDetalleProductoSnapshot.ResolverNombre(d),
                            Cantidad = d.Cantidad,
                            PrecioUnitario = d.PrecioUnitario,
                            Descuento = d.Descuento,
                            Subtotal = ObtenerSubtotalVisibleContrato(d)
                        })
                        .ToList()
                },
                Credito = new CreditoSnapshot
                {
                    Numero = credito.Numero,
                    EnDolares = credito.Modalidad == ModalidadCredito.Dolares,
                    CantidadCuotas = credito.CantidadCuotas,
                    MontoCuota = montoCuota,
                    TotalAPagar = totalAPagar,
                    FechaPrimeraCuota = primeraCuota.FechaVencimiento,
                    PlanCuotas = datos.PlanCuotas
                },
                Contrato = new ContratoSnapshot
                {
                    Numero = numeroContrato,
                    NumeroPagare = numeroPagare,
                    FechaEmision = fechaEmision
                },
                UsuarioGeneracion = usuario,
                Sucursal = datos.Venta.VendedorUser?.Sucursal,
                Caja = datos.Venta.AperturaCaja?.Caja?.Nombre
            };
        }

        private static decimal ObtenerSubtotalVisibleContrato(VentaDetalle detalle)
        {
            return detalle.SubtotalFinal > 0m
                ? detalle.SubtotalFinal
                : detalle.Subtotal;
        }

        /// <summary>
        /// Texto histórico de un contrato legado con sus variables ya resueltas (para migrarlo a
        /// documentos generados). Usa el mismo snapshot que usaba el PDF original.
        /// </summary>
        internal static (string Contrato, string Pagare) ResolverTextosHistoricos(ContratoVentaCredito contrato)
        {
            var snapshot = JsonSerializer.Deserialize<ContratoVentaCreditoSnapshot>(
                contrato.DatosSnapshotJson,
                SnapshotJsonOptions) ?? throw new InvalidOperationException("El snapshot del contrato es inválido.");

            var variables = CrearVariables(snapshot);
            return (ResolverVariables(contrato.TextoContratoSnapshot, variables),
                    ResolverVariables(contrato.TextoPagareSnapshot, variables));
        }

        private async Task<List<int>> ObtenerIdsDocumentosAdministrativosAsync(int ventaId)
        {
            var docs = await _context.DocumentosGenerados
                .AsNoTracking()
                .Where(d => d.VentaId == ventaId
                    && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado
                    && d.ContratoLegadoId == null
                    && d.Estado != EstadoDocumentoGenerado.Cancelado
                    && d.Estado != EstadoDocumentoGenerado.Reemplazado)
                .OrderBy(d => d.Id)
                .Select(d => new { d.Id, d.ContenidoRenderizado })
                .ToListAsync();

            return docs.Count > 0 && docs.All(d => DocumentoLayout.EsAdministrativo(d.ContenidoRenderizado))
                ? docs.Select(d => d.Id).ToList()
                : new List<int>();
        }

        private async Task<(string? Contrato, string? Pagare)> ObtenerTextosDocumentalesAsync(int ventaId)
        {
            var docs = await _context.DocumentosGenerados
                .AsNoTracking()
                .Include(d => d.TipoDocumento)
                .Where(d => d.VentaId == ventaId
                    && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado
                    && d.ContratoLegadoId == null
                    && d.Estado != EstadoDocumentoGenerado.Cancelado
                    && d.Estado != EstadoDocumentoGenerado.Reemplazado)
                .OrderByDescending(d => d.Id)
                .ToListAsync();

            return (docs.FirstOrDefault(d => d.TipoDocumento.Codigo == "CONTRATO")?.ContenidoRenderizado,
                    docs.FirstOrDefault(d => d.TipoDocumento.Codigo == "PAGARE")?.ContenidoRenderizado);
        }

        // Una sola autoridad de numeración: la secuencia documental de cada tipo. Sin tipos configurados
        // (instalación sin motor documental) se mantiene el contador legado.
        private async Task<(string Contrato, string Pagare)> ObtenerNumerosAsync()
        {
            if (_numeracion != null)
            {
                var tipos = await _context.TiposDocumento.AsNoTracking()
                    .Where(t => t.Codigo == "CONTRATO" || t.Codigo == "PAGARE")
                    .ToListAsync();
                var tipoContrato = tipos.FirstOrDefault(t => t.Codigo == "CONTRATO");
                var tipoPagare = tipos.FirstOrDefault(t => t.Codigo == "PAGARE");
                if (tipoContrato != null && tipoPagare != null)
                    return (await _numeracion.SiguienteNumeroAsync(tipoContrato.Id),
                            await _numeracion.SiguienteNumeroAsync(tipoPagare.Id));
            }

            return (await GenerarNumeroContratoAsync(), await GenerarNumeroPagareAsync());
        }

        private async Task EmitirDocumentosAsync(
            DatosContratoContexto datos,
            ContratoVentaCreditoSnapshot snapshot,
            string numeroContrato,
            string numeroPagare,
            string usuario)
        {
            var contexto = await ConstruirContextoDocumentalAsync(datos, snapshot);

            try
            {
                var resultado = await _documentoService!.ProcesarEventoAsync(new DocumentoEventoRequest
                {
                    Evento = EventosDocumentales.ContratoCreditoSolicitado,
                    Origen = new DocumentoOrigen { VentaId = datos.Venta.Id },
                    Contexto = contexto,
                    NumerosPreasignados = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["CONTRATO"] = numeroContrato,
                        ["PAGARE"] = numeroPagare
                    },
                    Usuario = usuario,
                    // Solo cuenta lo vigente: los documentos de un contrato invalidado (crédito reconfigurado) están cancelados y se emiten de nuevo.
                    ReemitirCancelados = true
                });
                // Etapa 2 (C-12): un crédito en dólares no tiene el formato anterior de respaldo (solo conoce pesos): sin el contrato Y el pagaré
                // vigentes del motor documental no hay contrato (se busca igual que al imprimir, así nunca queda uno confirmado que no se pueda imprimir).
                if (snapshot.Credito.EnDolares)
                {
                    var (textoContrato, textoPagare) = await ObtenerTextosDocumentalesAsync(datos.Venta.Id);
                    if (textoContrato is null || textoPagare is null)
                        throw new ContratoVentaCreditoValidacionException(
                            new[] { MotivoContratoDolaresSinDocumentos }.Concat(resultado.Errores.Select(e => e.Mensaje)).Distinct().ToList());
                }
            }
            catch (DocumentoObligatorioFallidoException ex)
            {
                // Mismo canal de rechazo controlado que las validaciones del contrato (el controller
                // lo muestra como mensaje de negocio, no como error inesperado).
                throw new ContratoVentaCreditoValidacionException(ex.Errores.Select(e => e.Mensaje).ToList());
            }
        }

        // El contexto sale del MISMO snapshot que el contrato legado (cuotas proyectadas incluidas),
        // así el documento nunca muestra un importe distinto al que luego se persiste.
        private async Task<DocumentoContexto> ConstruirContextoDocumentalAsync(DatosContratoContexto datos, ContratoVentaCreditoSnapshot snapshot)
        {
            var venta = datos.Venta;
            var credito = datos.Credito;
            var ctx = new DocumentoContexto
            {
                Ancla = AnclaDocumento.Venta,
                ClaveAncla = $"venta:{venta.Id}",
                VentaId = venta.Id,
                CreditoId = credito.Id
            };

            var empresa = await _context.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync();
            DocumentoContextoBuilder.AplicarEmpresa(ctx, empresa, datos.Plantilla);
            datos.InteresMora.AplicarA(ctx);
            DocumentoContextoBuilder.AplicarCliente(ctx, datos.Cliente);
            DocumentoContextoBuilder.AplicarFiador(ctx, credito.Garante);

            DocumentoContextoBuilder.AplicarOperacion(ctx, venta.Numero, FechaComercial.AComercial(venta.FechaVenta));
            ctx.Set("venta.numero", venta.Numero);
            ctx.Set("venta.fecha", FechaComercial.DiaComercial(venta.FechaVenta));
            ctx.Set("venta.total", venta.Total);
            ctx.Set("venta.subtotal", venta.Subtotal);
            ctx.Set("venta.tipoPago", venta.TipoPago.ToString());
            ctx.Set("venta.condicionPago", DocumentoContextoBuilder.CondicionPagoTexto(venta.TipoPago));
            ctx.Set("venta.sucursal", snapshot.Sucursal);
            ctx.Set("venta.caja", snapshot.Caja);
            ctx.Set("venta.conEnvio", await _context.VentaEnvios.AsNoTracking().AnyAsync(e => e.VentaId == venta.Id && !e.IsDeleted));

            // Marca y subrubro no viajan en el snapshot histórico: se toman del producto vigente (solo para presentar).
            var productoIds = venta.Detalles.Where(d => !d.IsDeleted).Select(d => d.ProductoId).Distinct().ToList();
            var productos = await _context.Productos.AsNoTracking()
                .Include(p => p.Marca).Include(p => p.Subcategoria).Include(p => p.Categoria)
                .Where(p => productoIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);
            var detalles = venta.Detalles.Where(d => !d.IsDeleted).OrderBy(d => d.Id).ToList();
            DocumentoContextoBuilder.AplicarProductos(ctx, snapshot.Venta.Productos.Select((p, i) =>
            {
                var detalle = i < detalles.Count ? detalles[i] : null;
                productos.TryGetValue(detalle?.ProductoId ?? 0, out var producto);
                return DocumentoContextoBuilder.ItemProducto(p.Codigo, producto?.Marca?.Nombre, p.Nombre, p.Cantidad, p.PrecioUnitario, p.Subtotal,
                    detalle?.ProductoId, producto?.Subcategoria?.Nombre ?? producto?.Categoria?.Nombre);
            }));

            ctx.Set("credito.numero", snapshot.Credito.Numero);
            ctx.Set("credito.total", snapshot.Credito.TotalAPagar);
            ctx.Set("credito.saldo", credito.SaldoPendiente);
            ctx.Set("credito.montoFinanciado", credito.MontoAprobado);
            ctx.Set("credito.cantidadCuotas", snapshot.Credito.CantidadCuotas);
            ctx.Set("credito.importeCuota", snapshot.Credito.MontoCuota);
            ctx.Set("credito.fechaPrimeraCuota", snapshot.Credito.FechaPrimeraCuota.Date);
            ctx.Set("credito.requiereFiador", credito.RequiereGarante);

            DocumentoContextoBuilder.AplicarCuotas(ctx, snapshot.Credito.PlanCuotas.Select(c =>
                DocumentoContextoBuilder.ItemCuota(c.NumeroCuota, c.MontoTotal, c.MontoCapital, c.MontoInteres, c.FechaVencimiento, "Pendiente")));
            DocumentoContextoBuilder.AplicarFinanciacion(ctx, venta.Total - credito.MontoAprobado, FechaComercial.AComercial(venta.FechaVenta));
            ctx.Set(DocumentoDolares.Marca, false);

            // Etapa 2 (C-12): datos en dólares con el plan del snapshot (el documento muestra lo que el contrato registró).
            if (snapshot.Credito.EnDolares)
                await new DocumentoContextoBuilder(_context, null, _reloj, _criterios).AplicarCreditoEnDolaresAsync(ctx, credito.Id,
                    snapshot.Credito.PlanCuotas.Select(c => new PlanCuotaProyectada(c.NumeroCuota, c.MontoCapital, c.MontoInteres, c.MontoTotal,
                        c.FechaVencimiento, Moneda: ModalidadCredito.Dolares, Gastos: c.MontoGastos)).ToList());

            return ctx;
        }

        private Task<string> GenerarNumeroContratoAsync() => GenerarNumeroAsync(TipoPrefijoNumeracion.ContratoCredito);

        private Task<string> GenerarNumeroPagareAsync() => GenerarNumeroAsync(TipoPrefijoNumeracion.Pagare);

        private async Task<string> GenerarNumeroAsync(TipoPrefijoNumeracion tipoPrefijo)
        {
            var prefijo = await PrefijosNumeracion.ObtenerAsync(_context, tipoPrefijo);
            var count = await _context.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().CountAsync();
            return $"{prefijo}-{_reloj.HoyComercial:yyyyMM}-{count + 1:D6}";
        }

        private byte[] GenerarPdfBytes(ContratoVentaCredito contrato, string? textoContratoDocumento = null, string? textoPagareDocumento = null)
        {
            QuestPDF.Settings.License = LicenseType.Community;

            var snapshot = JsonSerializer.Deserialize<ContratoVentaCreditoSnapshot>(
                contrato.DatosSnapshotJson,
                SnapshotJsonOptions) ?? throw new InvalidOperationException("El snapshot del contrato es inválido.");

            // Etapa 2 (C-12): el texto legado solo conoce pesos; un contrato en dólares se imprime únicamente con lo que emitió el motor documental.
            if (snapshot.Credito.EnDolares && (textoContratoDocumento is null || textoPagareDocumento is null))
                throw new ContratoVentaCreditoValidacionException(new List<string> { MotivoContratoDolaresSinDocumentos });

            var variables = CrearVariables(snapshot);
            // Si el motor documental ya emitió el contrato/pagaré, el PDF imprime ese contenido (única
            // fuente); solo los contratos anteriores al motor usan el texto resuelto del snapshot legado.
            var textoContrato = textoContratoDocumento ?? ResolverVariables(contrato.TextoContratoSnapshot, variables);
            var textoPagare = textoPagareDocumento ?? ResolverVariables(contrato.TextoPagareSnapshot, variables);

            var documento = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.6f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                    page.Header().Element(c => HeaderDocumento(c, "Contrato de Venta", contrato.NumeroContrato));
                    page.Content().PaddingVertical(10).Column(col =>
                    {
                        col.Spacing(8);
                        col.Item().Text(textoContrato).LineHeight(1.25f);
                        col.Item().PaddingTop(18).Element(FirmasContrato);
                    });
                    page.Footer().Element(FooterDocumento);
                });

                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.6f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                    page.Header().Element(c => HeaderDocumento(c, "Pagaré", contrato.NumeroPagare));
                    page.Content().PaddingVertical(10).Column(col =>
                    {
                        col.Spacing(8);
                        col.Item().Text(textoPagare).LineHeight(1.25f);
                        col.Item().PaddingTop(18).Element(FirmaPagare);
                    });
                    page.Footer().Element(FooterDocumento);
                });
            });

            return documento.GeneratePdf();
        }

        internal static Dictionary<string, string> CrearVariables(ContratoVentaCreditoSnapshot snapshot)
        {
            var productos = string.Join(
                Environment.NewLine,
                snapshot.Venta.Productos.Select(p =>
                    $"{p.Cantidad} x {p.Nombre} ({p.Codigo}) - {p.Subtotal:C2}"));

            var planCuotas = string.Join(
                Environment.NewLine,
                snapshot.Credito.PlanCuotas.Select(c =>
                    $"Cuota {c.NumeroCuota}: vence {c.FechaVencimiento:dd/MM/yyyy} - {c.MontoTotal:C2}"));

            // SALDO_FINANCIADO = total a pagar con intereses (suma real de las cuotas del plan, igual que
            // {{Credito.TotalAPagar}}: cuota x cantidad puede diferir con cuotas sin recargo o redondeo). Se conserva el nombre
            // de la variable por compatibilidad con las plantillas de contrato existentes.
            var saldoFinanciado = snapshot.Credito.TotalAPagar;
            var vendedorNombre   = snapshot.Vendedor.Nombre;
            var vendedorDom      = snapshot.Vendedor.Domicilio;
            var vendedorDni      = snapshot.Vendedor.DNI ?? string.Empty;
            var vendedorCuit     = snapshot.Vendedor.CUIT ?? string.Empty;
            var compradorNombre  = snapshot.Comprador.NombreCompleto;
            var compradorDni     = snapshot.Comprador.DNI;
            // «DNI», «LE», «Pasaporte», «CUIT»…; un contrato anterior sin tipo es DNI.
            var compradorTipoDoc = TiposDocumentoIdentidad.Abreviatura(snapshot.Comprador.TipoDocumento);
            var compradorCuil    = snapshot.Comprador.CUITCUIL ?? string.Empty;
            var compradorDom     = snapshot.Comprador.Domicilio;
            var compradorLocal   = snapshot.Comprador.Localidad;
            var compradorTel     = snapshot.Comprador.Telefono;
            var garanteNombre    = snapshot.Garante?.NombreCompleto ?? string.Empty;
            var garanteDni       = snapshot.Garante?.DNI ?? string.Empty;
            var garanteDom       = snapshot.Garante?.Domicilio ?? string.Empty;
            var garanteRelacion  = snapshot.Garante?.Relacion ?? string.Empty;
            var ventaNumero      = snapshot.Venta.Numero;
            var ventaFecha       = snapshot.Venta.Fecha.ToString("dd/MM/yyyy");
            var ventaTotal       = snapshot.Venta.Total.ToString("C2");
            var creditoNumero    = snapshot.Credito.Numero;
            var cantCuotas       = snapshot.Credito.CantidadCuotas.ToString();
            var montoCuota       = snapshot.Credito.MontoCuota.ToString("C2");
            var totalPagar       = snapshot.Credito.TotalAPagar.ToString("C2");
            var fechaPrimera     = snapshot.Credito.FechaPrimeraCuota.ToString("dd/MM/yyyy");
            var contratoNum      = snapshot.Contrato.Numero;
            var pagareNum        = snapshot.Contrato.NumeroPagare;
            var fechaEmision     = snapshot.Contrato.FechaEmision.ToString("dd/MM/yyyy HH:mm");
            var usuario          = snapshot.UsuarioGeneracion;
            var sucursal         = snapshot.Sucursal ?? string.Empty;
            var caja             = snapshot.Caja ?? string.Empty;

            return new Dictionary<string, string>
            {
                // Formato legacy (compatibilidad con plantillas existentes)
                ["{{Vendedor.Nombre}}"]          = vendedorNombre,
                ["{{Vendedor.Domicilio}}"]        = vendedorDom,
                ["{{Vendedor.DNI}}"]              = vendedorDni,
                ["{{Vendedor.CUIT}}"]             = vendedorCuit,
                ["{{Comprador.NombreCompleto}}"]  = compradorNombre,
                ["{{Comprador.DNI}}"]             = compradorDni,
                ["{{Comprador.TipoDocumento}}"]   = compradorTipoDoc,
                ["{{Comprador.CUITCUIL}}"]        = compradorCuil,
                ["{{Comprador.Domicilio}}"]       = compradorDom,
                ["{{Comprador.Localidad}}"]       = compradorLocal,
                ["{{Comprador.Telefono}}"]        = compradorTel,
                ["{{Garante.NombreCompleto}}"]    = garanteNombre,
                ["{{Garante.DNI}}"]               = garanteDni,
                ["{{Garante.Domicilio}}"]         = garanteDom,
                ["{{Garante.Relacion}}"]          = garanteRelacion,
                ["{{Venta.Numero}}"]              = ventaNumero,
                ["{{Venta.Fecha}}"]               = ventaFecha,
                ["{{Venta.Total}}"]               = ventaTotal,
                ["{{Venta.Productos}}"]           = productos,
                ["{{Credito.Numero}}"]            = creditoNumero,
                ["{{Credito.CantidadCuotas}}"]    = cantCuotas,
                ["{{Credito.MontoCuota}}"]        = montoCuota,
                ["{{Credito.TotalAPagar}}"]       = totalPagar,
                ["{{Credito.FechaPrimeraCuota}}"] = fechaPrimera,
                ["{{Credito.PlanCuotas}}"]        = planCuotas,
                ["{{Contrato.Numero}}"]           = contratoNum,
                ["{{Pagare.Numero}}"]             = pagareNum,
                ["{{Contrato.FechaEmision}}"]     = fechaEmision,
                ["{{UsuarioGeneracion}}"]         = usuario,
                ["{{Sucursal}}"]                  = sucursal,
                ["{{Caja}}"]                      = caja,
                // Formato nuevo con nombres de variable MAYÚSCULAS
                ["{{VENDEDOR_NOMBRE}}"]           = vendedorNombre,
                ["{{VENDEDOR_DOMICILIO}}"]        = vendedorDom,
                ["{{VENDEDOR_DNI}}"]              = vendedorDni,
                ["{{VENDEDOR_CUIT}}"]             = vendedorCuit,
                ["{{COMPRADOR_NOMBRE}}"]          = compradorNombre,
                ["{{COMPRADOR_DNI}}"]             = compradorDni,
                ["{{COMPRADOR_TIPO_DOCUMENTO}}"]  = compradorTipoDoc,
                ["{{COMPRADOR_CUIL}}"]            = compradorCuil,
                ["{{COMPRADOR_DOMICILIO}}"]       = compradorDom,
                ["{{COMPRADOR_LOCALIDAD}}"]       = compradorLocal,
                ["{{COMPRADOR_TELEFONO}}"]        = compradorTel,
                ["{{GARANTE_NOMBRE}}"]            = garanteNombre,
                ["{{GARANTE_DNI}}"]               = garanteDni,
                ["{{GARANTE_DOMICILIO}}"]         = garanteDom,
                ["{{GARANTE_RELACION}}"]          = garanteRelacion,
                ["{{NUMERO_CONTRATO}}"]           = contratoNum,
                ["{{NUMERO_PAGARE}}"]             = pagareNum,
                ["{{FECHA_OPERACION}}"]           = ventaFecha,
                ["{{FECHA_HORA_EMISION}}"]        = fechaEmision,
                ["{{PRODUCTOS_DETALLE}}"]         = productos,
                ["{{PRECIO_TOTAL}}"]              = ventaTotal,
                ["{{SALDO_FINANCIADO}}"]          = saldoFinanciado.ToString("C2"),
                ["{{CANTIDAD_CUOTAS}}"]           = cantCuotas,
                ["{{VALOR_CUOTA}}"]               = montoCuota,
                ["{{PLAN_CUOTAS}}"]               = planCuotas,
                ["{{INTERES_MORA}}"]              = snapshot.Vendedor.InteresMoraDiarioPorcentaje.ToString("F4"),
                ["{{INTERES_MORA_TEXTO}}"]        = snapshot.Vendedor.InteresMoraTexto ?? string.Empty,
                ["{{USUARIO_GENERACION}}"]        = usuario,
                ["{{SUCURSAL}}"]                  = sucursal,
                ["{{CAJA}}"]                      = caja,
            };
        }

        private static string ResolverVariables(string template, Dictionary<string, string> variables)
        {
            var resultado = template;
            foreach (var variable in variables)
                resultado = resultado.Replace(variable.Key, variable.Value, StringComparison.Ordinal);

            return resultado;
        }

        private void HeaderDocumento(IContainer container, string titulo, string numero)
        {
            container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingBottom(8).Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(titulo).SemiBold().FontSize(18).FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Número: {numero}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });
                row.ConstantItem(120).AlignRight().Text(_reloj.AhoraComercial.ToString("dd/MM/yyyy HH:mm"))
                    .FontSize(9).FontColor(Colors.Grey.Darken1);
            });
        }

        private static void FooterDocumento(IContainer container)
        {
            container.BorderTop(1).BorderColor(Colors.Grey.Lighten2).PaddingTop(6).AlignCenter().Text(text =>
            {
                text.Span("Generado por TheBuryProject - Página ");
                text.CurrentPageNumber();
                text.Span(" de ");
                text.TotalPages();
            });
        }

        private static void FirmasContrato(IContainer container)
        {
            container.Row(row =>
            {
                row.RelativeItem().Element(c => FirmaLinea(c, "Vendedor"));
                row.RelativeItem().Element(c => FirmaLinea(c, "Comprador"));
                row.RelativeItem().Element(c => FirmaLinea(c, "Fiador / Garante"));
            });
        }

        private static void FirmaPagare(IContainer container)
        {
            container.AlignRight().Width(220).Element(c => FirmaLinea(c, "Firma y aclaración"));
        }

        private static void FirmaLinea(IContainer container, string label)
        {
            container.PaddingTop(35).Column(col =>
            {
                col.Item().BorderTop(1).BorderColor(Colors.Grey.Darken2).PaddingTop(4).AlignCenter().Text(label).FontSize(9);
            });
        }

        private string ResolverRutaContrato(string rutaRelativa)
        {
            var root = Path.GetFullPath(_environment.ContentRootPath);
            var fullPath = Path.GetFullPath(Path.Combine(root, rutaRelativa.Replace('/', Path.DirectorySeparatorChar)));

            if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La ruta del contrato es inválida.");

            return fullPath;
        }

        private static string CalcularSha256(byte[] bytes)
        {
            var hash = SHA256.HashData(bytes);
            return Convert.ToHexString(hash);
        }

        private static string SanitizeFileName(string value)
        {
            var invalid = Path.GetInvalidFileNameChars().ToHashSet();
            var builder = new StringBuilder(value.Length);
            foreach (var ch in value)
                builder.Append(invalid.Contains(ch) ? '_' : ch);

            return builder.ToString();
        }

        // Discrimina la violación del índice único IX_ContratosVentaCredito_VentaId (definido en
        // AppDbContext.cs como HasIndex(e => e.VentaId).IsUnique().HasFilter("IsDeleted = 0"), sin
        // HasDatabaseName explícito → EF genera ese nombre) del resto de los DbUpdateException
        // posibles. No hay una forma portable entre proveedores (SqlServer en producción, Sqlite en
        // tests) de inspeccionar el número/código de error sin acoplarse a un proveedor concreto,
        // así que se busca el nombre del índice (mensaje real de SqlServer) o la combinación
        // "UNIQUE constraint failed" + tabla.columna (mensaje real de Sqlite) en el mensaje de la
        // excepción interna. Cualquier otro DbUpdateException (mensaje que no matchea ninguno de
        // los dos patrones) no entra por este catch y se propaga normalmente.
        // internal (no private): TheBuryProyect.Tests tiene InternalsVisibleTo (ver
        // TheBuryProyect.csproj) — se usa para verificar contra una DbUpdateException real de
        // Sqlite (CasoH2/CasoH3) que el patrón de mensaje realmente discrimina esta constraint y
        // no cualquier otra, sin necesitar reflection ni simular una carrera real de dos conexiones.
        internal static bool EsViolacionIndiceUnicoVentaId(DbUpdateException ex)
        {
            var mensaje = ex.InnerException?.Message ?? ex.Message;

            if (mensaje.Contains("IX_ContratosVentaCredito_VentaId", StringComparison.OrdinalIgnoreCase))
                return true;

            return mensaje.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase)
                && mensaje.Contains("ContratosVentaCredito.VentaId", StringComparison.OrdinalIgnoreCase);
        }

        private static void AgregarSiVacio(
            string? valor,
            string mensaje,
            ContratoVentaCreditoValidacionResult result,
            FaltaConfiguracion? falta = null)
        {
            if (!string.IsNullOrWhiteSpace(valor))
                return;
            if (falta is { } f)
                result.AgregarFalta(mensaje, f);
            else
                result.Errores.Add(mensaje);
        }
    }
}
