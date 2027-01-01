using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class PlantillaContratoCreditoService : IPlantillaContratoCreditoService
    {
        /// <summary>Sin «Datos de la empresa» no hay de dónde tomar el vendedor: la plantilla no se guarda ni se activa.</summary>
        public const string MensajeSinDatosDeEmpresa =
            "Faltan los datos de la empresa, que son los del vendedor en el contrato. Cargalos en Configuración › Datos y documentos › Datos de la empresa.";

        private readonly AppDbContext _context;
        private readonly ILogger<PlantillaContratoCreditoService> _logger;
        private readonly IRelojComercial _reloj;

        public PlantillaContratoCreditoService(
            AppDbContext context,
            ILogger<PlantillaContratoCreditoService> logger,
            IRelojComercial? reloj = null)
        {
            _context = context;
            _logger = logger;
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        public async Task<PlantillaContratoListadoViewModel> ObtenerListadoAsync()
        {
            var plantillas = await _context.PlantillasContratoCredito
                .AsNoTracking()
                .OrderByDescending(p => p.Activa)
                .ThenByDescending(p => p.VigenteDesde)
                .ThenByDescending(p => p.Id)
                .ToListAsync();
            var enUso = await ObtenerEnUsoAsync();

            return new PlantillaContratoListadoViewModel
            {
                Plantillas = plantillas.Select(MapToViewModel).ToList(),
                EnUsoId = enUso?.Id,
                Impreso = enUso == null ? ImpresoPlantillaContrato.Coincide : await CompararConElImpresoAsync(enUso)
            };
        }

        public async Task<PlantillaContratoCreditoViewModel?> ObtenerAsync(int id)
        {
            var plantilla = await _context.PlantillasContratoCredito.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
            return plantilla == null ? null : MapToViewModel(plantilla);
        }

        public async Task<PlantillaContratoCreditoViewModel> ObtenerParaEdicionAsync()
        {
            var plantilla = await _context.PlantillasContratoCredito
                .AsNoTracking()
                .EnUsoOMasRecienteAsync(_reloj.InicioDiaComercial);

            return plantilla == null
                ? CrearModeloInicial()
                : MapToViewModel(plantilla);
        }

        public async Task<bool> CompletarVendedorDesdeEmpresaAsync(PlantillaContratoCreditoViewModel model)
        {
            var empresa = await ObtenerEmpresaAsync();
            model.NombreVendedor = empresa?.Nombre ?? string.Empty;
            model.DomicilioVendedor = empresa?.Domicilio ?? string.Empty;
            model.DniVendedor = empresa?.Dni;
            model.TipoDocumentoVendedor = empresa?.TipoDocumento;
            model.CuitVendedor = empresa?.Cuit;
            model.CiudadFirma = empresa?.Ciudad ?? string.Empty;
            model.Jurisdiccion = empresa?.Jurisdiccion ?? string.Empty;
            return empresa != null;
        }

        public Task<PlantillaContratoCreditoViewModel> GuardarAsync(PlantillaContratoCreditoViewModel model)
            => GuardarAsync(model, reemplazaALasDemas: true);

        public Task<PlantillaContratoCreditoViewModel> GuardarEnListadoAsync(PlantillaContratoCreditoViewModel model)
            => GuardarAsync(model, reemplazaALasDemas: false);

        private async Task<PlantillaContratoCreditoViewModel> GuardarAsync(PlantillaContratoCreditoViewModel model, bool reemplazaALasDemas)
        {
            if (model.VigenteHasta.HasValue && model.VigenteHasta.Value.Date < model.VigenteDesde.Date)
                throw new InvalidOperationException("La fecha de fin de vigencia no puede ser anterior al inicio.");

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                await _context.ReservarPlantillasDeContratoAsync();
                var empresa = await ObtenerEmpresaObligatoriaAsync();
                var enUsoAntes = (await ObtenerEnUsoAsync())?.Id;
                PlantillaContratoCredito plantilla;

                if (model.Id > 0)
                {
                    plantilla = await _context.PlantillasContratoCredito
                        .FirstOrDefaultAsync(p => p.Id == model.Id)
                        ?? throw new InvalidOperationException("La plantilla indicada no existe.");
                }
                else
                {
                    plantilla = new PlantillaContratoCredito();
                    _context.PlantillasContratoCredito.Add(plantilla);
                }

                MapToEntity(model, plantilla);
                CopiarVendedor(empresa, plantilla);

                // Una programada o vencida no reemplaza a nadie: si apagara a las demás, hoy no quedaría ninguna para generar contratos.
                if (reemplazaALasDemas && RigeHoy(plantilla))
                {
                    var otrasActivas = await _context.PlantillasContratoCredito
                        .Where(p => p.Id != plantilla.Id && p.Activa)
                        .ToListAsync();

                    foreach (var otra in otrasActivas)
                        otra.Activa = false;
                }

                await _context.SaveChangesAsync();
                await SincronizarSiCorrespondeAsync(plantilla.Id, enUsoAntes);
                await transaction.CommitAsync();

                _logger.LogInformation(
                    "Plantilla de contrato de crédito {PlantillaId} guardada. Activa:{Activa}",
                    plantilla.Id,
                    plantilla.Activa);

                return MapToViewModel(plantilla);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<PlantillaContratoCreditoViewModel?> CambiarActivaAsync(int id)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.ReservarPlantillasDeContratoAsync();

            var plantilla = await _context.PlantillasContratoCredito.FirstOrDefaultAsync(p => p.Id == id);
            if (plantilla == null)
                return null;

            var enUsoAntes = (await ObtenerEnUsoAsync())?.Id;
            // Al activarla toma el vendedor de «Datos de la empresa»; sin esos datos no se activa. Desactivar no los necesita.
            if (!plantilla.Activa)
                CopiarVendedor(await ObtenerEmpresaObligatoriaAsync(), plantilla);
            plantilla.Activa = !plantilla.Activa;
            await _context.SaveChangesAsync();
            await SincronizarSiCorrespondeAsync(plantilla.Id, enUsoAntes);
            await transaction.CommitAsync();

            _logger.LogInformation("Plantilla de contrato de crédito {PlantillaId} Activa:{Activa}", plantilla.Id, plantilla.Activa);
            return MapToViewModel(plantilla);
        }

        public async Task<string?> AplicarAlImpresoAsync()
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.ReservarPlantillasDeContratoAsync();

            var enUso = await ObtenerEnUsoAsync();
            if (enUso == null || await CompararConElImpresoAsync(enUso) != ImpresoPlantillaContrato.Difiere)
                return null;

            await SincronizarAsync(enUso);
            await transaction.CommitAsync();

            _logger.LogInformation("Plantilla de contrato de crédito {PlantillaId} aplicada al impreso", enUso.Id);
            return enUso.Nombre;
        }

        private Task<PlantillaContratoCredito?> ObtenerEnUsoAsync()
            => _context.PlantillasContratoCredito.AsNoTracking().EnUsoAl(_reloj.InicioDiaComercial).FirstOrDefaultAsync();

        private bool RigeHoy(PlantillaContratoCredito plantilla)
            => new[] { plantilla }.AsQueryable().EnUsoAl(_reloj.InicioDiaComercial).Any();

        /// <summary>
        /// Solo si la modificada es la que está en uso, o si el cambio hizo que pasara a usarse otra. En el resto de los casos el impreso no
        /// se toca: volver a copiar la plantilla en uso pisaría lo que se haya editado directamente en Documentos.
        /// </summary>
        private async Task SincronizarSiCorrespondeAsync(int modificadaId, int? enUsoAntes)
        {
            var enUso = await ObtenerEnUsoAsync();
            if (enUso != null && (enUso.Id == modificadaId || enUso.Id != enUsoAntes))
                await SincronizarAsync(enUso);
        }

        private async Task SincronizarAsync(PlantillaContratoCredito enUso)
        {
            // Los textos de contrato/pagaré son las plantillas estándar del motor documental: si cambiaron se registra una versión
            // nueva (los documentos ya emitidos conservan la versión con la que se generaron).
            await DocumentoSeeder.SincronizarPlantillasLegadasAsync(_context, enUso);
            // El vendedor va en un solo sentido: de «Datos de la empresa» a la plantilla en uso, nunca al revés.
            if (await ObtenerEmpresaAsync() is { } empresa)
                CopiarVendedor(empresa, await _context.PlantillasContratoCredito.FirstAsync(p => p.Id == enUso.Id));
            await _context.SaveChangesAsync();
        }

        private Task<EmpresaConfiguracion?> ObtenerEmpresaAsync()
            => _context.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync();

        private async Task<EmpresaConfiguracion> ObtenerEmpresaObligatoriaAsync()
            => await ObtenerEmpresaAsync() ?? throw new DocumentoException(DocumentoErrores.Operacion, MensajeSinDatosDeEmpresa);

        /// <summary>
        /// Los datos del vendedor tal como están en «Datos de la empresa», igual que los copia DocumentoConfiguracionService al guardarla.
        /// El contrato los lee de la plantilla y los congela en su snapshot: los ya emitidos no cambian.
        /// </summary>
        private static void CopiarVendedor(EmpresaConfiguracion empresa, PlantillaContratoCredito plantilla)
        {
            plantilla.NombreVendedor = empresa.Nombre;
            plantilla.DomicilioVendedor = empresa.Domicilio;
            plantilla.DniVendedor = empresa.Dni;
            plantilla.TipoDocumentoVendedor = empresa.TipoDocumento;
            plantilla.CuitVendedor = empresa.Cuit;
            plantilla.CiudadFirma = empresa.Ciudad;
            plantilla.Jurisdiccion = empresa.Jurisdiccion;
        }

        /// <summary>
        /// Compara la plantilla en uso con lo que emite el motor documental al pedir el contrato. Sin reglas activas para ese evento, el
        /// impreso sale directamente de la plantilla (ContratoVentaCreditoService), así que coincide por definición.
        /// </summary>
        private async Task<ImpresoPlantillaContrato> CompararConElImpresoAsync(PlantillaContratoCredito enUso)
        {
            var reglas = _context.ReglasDocumento.AsNoTracking()
                .Where(r => r.Activa && r.EventoCodigo == EventosDocumentales.ContratoCreditoSolicitado);
            var directas = reglas.Where(r => r.PlantillaDocumentoId != null).Select(r => r.PlantillaDocumento!);
            var deUnPaquete = reglas.Where(r => r.PaqueteDocumentalId != null)
                .SelectMany(r => r.PaqueteDocumental!.Items).Select(i => i.PlantillaDocumento);

            var emitidas = new List<(int Id, string Codigo, string Tipo, int Version)>();
            foreach (var origen in new[] { directas, deUnPaquete })
            {
                emitidas.AddRange((await origen
                        .Where(p => p.TipoDocumento.Codigo == "CONTRATO" || p.TipoDocumento.Codigo == "PAGARE")
                        .Select(p => new { p.Id, p.Codigo, Tipo = p.TipoDocumento.Codigo, p.VersionActual })
                        .ToListAsync())
                    .Select(p => (p.Id, p.Codigo, p.Tipo, p.VersionActual)));
            }

            if (emitidas.Count == 0)
                return ImpresoPlantillaContrato.Coincide;
            if (emitidas.Any(p => p.Codigo is not (DocumentoSeeder.CodContratoEstandar or DocumentoSeeder.CodPagareEstandar)))
                return ImpresoPlantillaContrato.OtraPlantilla;

            foreach (var plantilla in emitidas.Distinct())
            {
                var impreso = await _context.PlantillasDocumentoVersion.AsNoTracking()
                    .Where(v => v.PlantillaDocumentoId == plantilla.Id && v.Numero == plantilla.Version)
                    .Select(v => v.Contenido)
                    .FirstOrDefaultAsync();
                var propio = plantilla.Codigo == DocumentoSeeder.CodContratoEstandar ? enUso.TextoContrato : enUso.TextoPagare;
                if (DocumentoSeeder.NormalizarTexto(impreso) != DocumentoSeeder.NormalizarTexto(propio))
                    return ImpresoPlantillaContrato.Difiere;
            }

            var empresa = await ObtenerEmpresaAsync();
            return empresa == null || MismaEmpresa(empresa, enUso) ? ImpresoPlantillaContrato.Coincide : ImpresoPlantillaContrato.Difiere;
        }

        private static bool MismaEmpresa(EmpresaConfiguracion empresa, PlantillaContratoCredito plantilla)
        {
            static string Valor(string? texto) => texto?.Trim() ?? string.Empty;
            // Sin tipo vale como DNI (datos anteriores al tipo de documento).
            static string Tipo(string? tipo) => TiposDocumentoIdentidad.NormalizarTipo(tipo) ?? TiposDocumentoIdentidad.Dni;

            return Valor(empresa.Nombre) == Valor(plantilla.NombreVendedor)
                && Valor(empresa.Cuit) == Valor(plantilla.CuitVendedor)
                && Valor(empresa.Dni) == Valor(plantilla.DniVendedor)
                && (Valor(empresa.Dni).Length == 0 || Tipo(empresa.TipoDocumento) == Tipo(plantilla.TipoDocumentoVendedor))
                && Valor(empresa.Domicilio) == Valor(plantilla.DomicilioVendedor)
                && Valor(empresa.Ciudad) == Valor(plantilla.CiudadFirma)
                && Valor(empresa.Jurisdiccion) == Valor(plantilla.Jurisdiccion);
        }

        private PlantillaContratoCreditoViewModel CrearModeloInicial()
        {
            return new PlantillaContratoCreditoViewModel
            {
                Nombre = "Contrato de venta - Crédito personal",
                Activa = true,
                VigenteDesde = _reloj.InicioDiaComercial,
                InteresMoraDiarioPorcentaje = 0m
            };
        }

        private static PlantillaContratoCreditoViewModel MapToViewModel(PlantillaContratoCredito plantilla)
        {
            return new PlantillaContratoCreditoViewModel
            {
                Id = plantilla.Id,
                Nombre = plantilla.Nombre,
                Activa = plantilla.Activa,
                NombreVendedor = plantilla.NombreVendedor,
                DomicilioVendedor = plantilla.DomicilioVendedor,
                DniVendedor = plantilla.DniVendedor,
                TipoDocumentoVendedor = plantilla.TipoDocumentoVendedor,
                CuitVendedor = plantilla.CuitVendedor,
                CiudadFirma = plantilla.CiudadFirma,
                Jurisdiccion = plantilla.Jurisdiccion,
                InteresMoraDiarioPorcentaje = plantilla.InteresMoraDiarioPorcentaje,
                TextoContrato = plantilla.TextoContrato,
                TextoPagare = plantilla.TextoPagare,
                VigenteDesde = plantilla.VigenteDesde.Date,
                VigenteHasta = plantilla.VigenteHasta?.Date,
                CreatedAt = plantilla.CreatedAt,
                UpdatedAt = plantilla.UpdatedAt,
                CreatedBy = plantilla.CreatedBy,
                UpdatedBy = plantilla.UpdatedBy
            };
        }

        private static void MapToEntity(PlantillaContratoCreditoViewModel model, PlantillaContratoCredito plantilla)
        {
            plantilla.Nombre = model.Nombre.Trim();
            plantilla.Activa = model.Activa;
            // Los datos del vendedor no se toman del formulario: los copia CopiarVendedor desde «Datos de la empresa».
            plantilla.InteresMoraDiarioPorcentaje = model.InteresMoraDiarioPorcentaje;
            plantilla.TextoContrato = DocumentoSeeder.NormalizarTexto(model.TextoContrato);
            plantilla.TextoPagare = DocumentoSeeder.NormalizarTexto(model.TextoPagare);
            plantilla.VigenteDesde = model.VigenteDesde.Date;
            plantilla.VigenteHasta = model.VigenteHasta?.Date;
        }
    }
}
