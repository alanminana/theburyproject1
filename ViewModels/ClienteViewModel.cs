using System.ComponentModel.DataAnnotations;
using System.Linq;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para crear y editar clientes
    /// NOTA: Los checkboxes de documentación fueron eliminados
    /// La documentación se sube a través de la sección de Documentación
    /// </summary>
    public class ClienteViewModel : IValidatableObject
    {
        private string? _cuilPrefijo;
        private string? _cuilVerificador;
        private string? _cuilCuitLibre;

        public int Id { get; set; }

        [Required(ErrorMessage = "El tipo de documento es requerido")]
        public string TipoDocumento { get; set; } = "DNI";

        [Required(ErrorMessage = "El número de documento es requerido")]
        [StringLength(20)]
        [Display(Name = "Número de documento")]
        [DocumentoArgentino(nameof(TipoDocumento))]
        public string NumeroDocumento { get; set; } = string.Empty;

        [Required(ErrorMessage = "El apellido es requerido")]
        [StringLength(100)]
        [SoloLetras(MinLength = 2)]
        public string Apellido { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre es requerido")]
        [StringLength(100)]
        [SoloLetras(MinLength = 2)]
        public string Nombre { get; set; } = string.Empty;

        public string? NombreCompleto { get; set; }
        public int? Edad { get; set; }

        [DataType(DataType.Date)]
        public DateTime? FechaNacimiento { get; set; }

        public string? EstadoCivil { get; set; }

        // CUIL/CUIT según el tipo de documento (TiposDocumentoIdentidad.ModoCuil):
        //  - DNI, LE y LC: por partes XX-número-X. El número central no se edita desde acá (es NumeroDocumento,
        //    la autoridad); solo el prefijo (2) y el verificador (1). Vacíos se guardan como 0.
        //  - CUIT, CUIL y CDI: es el mismo número de documento.
        //  - CI, Pasaporte y Documento extranjero: se carga completo en CuilCuitLibre (opcional).

        /// <summary>
        /// Prefijo del CUIL (2 dígitos). Editable. Vacío o incompleto se completa con 0 al armar el CUIL.
        /// </summary>
        [Display(Name = "Prefijo CUIL")]
        [RegularExpression(@"^\d{0,2}$", ErrorMessage = "El prefijo del CUIL admite hasta 2 dígitos numéricos.")]
        public string? CuilPrefijo
        {
            get => _cuilPrefijo;
            set => _cuilPrefijo = NormalizeDigitsOrNull(value);
        }

        /// <summary>
        /// Dígito verificador del CUIL (1 dígito). Editable. Vacío se completa con 0 al armar el CUIL.
        /// </summary>
        [Display(Name = "Dígito verificador CUIL")]
        [RegularExpression(@"^\d?$", ErrorMessage = "El dígito verificador del CUIL admite un solo dígito numérico.")]
        public string? CuilVerificador
        {
            get => _cuilVerificador;
            set => _cuilVerificador = NormalizeDigitsOrNull(value);
        }

        /// <summary>
        /// CUIL, CUIT o CDI completo (11 dígitos) de quien se identifica con CI, Pasaporte o Documento extranjero.
        /// Opcional: sin él no se consulta el BCRA. Solo se usa con esos tipos.
        /// </summary>
        [Display(Name = "CUIL, CUIT o CDI")]
        public string? CuilCuitLibre
        {
            get => _cuilCuitLibre;
            set => _cuilCuitLibre = NormalizeDigitsOrNull(value);
        }

        /// <summary>
        /// CUIL/CUIT completo (11 dígitos) que se persiste y se usa para BCRA. No se edita directamente: depende del
        /// tipo de documento. Con DNI, LE o LC se arma con el prefijo, el número (NumeroDocumento) y el verificador,
        /// completando con 0 lo que falte; con CUIT, CUIL o CDI es el número de documento; con los demás tipos es
        /// <see cref="CuilCuitLibre"/>. Al asignarlo (carga desde la entidad) se reparte en los campos editables.
        /// </summary>
        [Display(Name = "CUIL/CUIT")]
        public string? CuilCuit
        {
            get
            {
                var tipo = TiposDocumentoIdentidad.BuscarODni(TipoDocumento);
                return TiposDocumentoIdentidad.ModoCuil(TipoDocumento) switch
                {
                    ModoCuilDocumento.Partes => CuilHelper.Componer(_cuilPrefijo, NumeroDocumento, _cuilVerificador, tipo?.Minimo ?? 7),
                    ModoCuilDocumento.Numero => NumeroComoCuil(NumeroDocumento),
                    _ => _cuilCuitLibre,
                };
            }
            set
            {
                (_cuilPrefijo, _cuilVerificador) = CuilHelper.Descomponer(value);
                // Un CUIL real nunca empieza con 0: el "00" + DNI + "0" con que se guarda "sin cargar" no se arrastra.
                var digits = NormalizeDigitsOrNull(value);
                _cuilCuitLibre = digits is { Length: 11 } && digits[0] != '0' ? digits : null;
            }
        }

        private static string? NumeroComoCuil(string? numeroDocumento)
        {
            var digits = NormalizeDigitsOrNull(numeroDocumento);
            return digits is { Length: 11 } ? digits : null;
        }

        // Campos BCRA (solo lectura, se rellenan desde el servicio)
        public int? SituacionCrediticiaBcra { get; set; }
        public string? SituacionCrediticiaDescripcion { get; set; }
        public string? SituacionCrediticiaPeriodo { get; set; }
        public DateTime? SituacionCrediticiaUltimaConsultaUtc { get; set; }
        public bool? SituacionCrediticiaConsultaOk { get; set; }

        // Última consulta BCRA exitosa (FASE 11C), separada del último intento.
        public int? SituacionCrediticiaBcraUltimoExito { get; set; }
        public string? SituacionCrediticiaDescripcionUltimoExito { get; set; }
        public string? SituacionCrediticiaPeriodoUltimoExito { get; set; }
        public DateTime? SituacionCrediticiaUltimoExitoUtc { get; set; }

        // Datos de cónyuge (opcionales)
        [StringLength(200)]
        [SoloLetras(MinLength = 2, MaxWords = 6)]
        public string? ConyugeNombreCompleto { get; set; }

        [StringLength(20)]
        public string? ConyugeTipoDocumento { get; set; }

        [StringLength(20)]
        [Display(Name = "Número de documento del cónyuge")]
        [DocumentoArgentino(nameof(ConyugeTipoDocumento))]
        public string? ConyugeNumeroDocumento { get; set; }

        [StringLength(20)]
        [Display(Name = "Teléfono del cónyuge")]
        [TelefonoArgentino]
        public string? ConyugeTelefono { get; set; }

        [Display(Name = "Sueldo del cónyuge")]
        [MontoArgentino]
        public decimal? ConyugeSueldo { get; set; }

        // Código de área y número van en campos separados. El servidor solo pone el límite técnico al área y el filtro
        // de caracteres al número: el formato (área de 2 a 4 números, número de 6 a 10) lo controla el formulario sobre
        // lo que el usuario cambia, para no frenar la edición de un cliente con datos históricos (Calidad de datos los marca).
        [StringLength(10)]
        [Display(Name = "Código de área")]
        public string? CodigoArea { get; set; }

        [StringLength(20)]
        [TelefonoArgentino(MinDigits = 6)]
        public string? Telefono { get; set; }

        [StringLength(10)]
        [Display(Name = "Código de área alternativo")]
        public string? CodigoAreaAlternativo { get; set; }

        [StringLength(20)]
        [TelefonoArgentino(MinDigits = 6)]
        public string? TelefonoAlternativo { get; set; }

        [EmailAddress(ErrorMessage = "Email inválido")]
        [StringLength(100)]
        public string? Email { get; set; }

        [Required(ErrorMessage = "El domicilio es requerido")]
        [StringLength(200)]
        public string? Domicilio { get; set; }

        [StringLength(100)]
        [NombreLugar]
        public string? Localidad { get; set; }

        [StringLength(100)]
        [NombreLugar(PermitirDigitos = false)]
        public string? Provincia { get; set; }

        [StringLength(10)]
        [CodigoPostalArgentino]
        public string? CodigoPostal { get; set; }

        // Datos laborales
        [StringLength(200)]
        public string? Empleador { get; set; }

        [StringLength(100)]
        public string? TipoEmpleo { get; set; }

        [MontoArgentino]
        public decimal? Sueldo { get; set; }

        [StringLength(20)]
        [TelefonoArgentino]
        public string? TelefonoLaboral { get; set; }

        /// <summary>
        /// Indica si el cliente presentó recibo de sueldo (compatibilidad con la entidad)
        /// </summary>
        public bool TieneReciboSueldo { get; set; } = false;

        [StringLength(50)]
        public string? TiempoTrabajo { get; set; }

        // Control de riesgo
        
        /// <summary>
        /// Nivel de riesgo crediticio (1-5)
        /// </summary>
        [Display(Name = "Calificación Crediticia")]
        public NivelRiesgoCredito NivelRiesgo { get; set; } = NivelRiesgoCredito.AprobadoCondicional;

        /// <summary>
        /// Puntaje numérico derivado del nivel de riesgo (para compatibilidad)
        /// </summary>
        public decimal PuntajeRiesgo { get; set; } = 6.0m;

        public bool Activo { get; set; } = true;

        /// <summary>
        /// Condición frente al IVA (DEC-12). En el alta llega preseleccionada con la condición por defecto de la empresa.
        /// </summary>
        [Required(ErrorMessage = "Elegí la condición frente al IVA")]
        [EnumDataType(typeof(CondicionIvaCliente), ErrorMessage = "Condición frente al IVA inválida")]
        [Display(Name = "Condición frente al IVA")]
        public CondicionIvaCliente? CondicionIva { get; set; }

        [StringLength(500)]
        public string? Observaciones { get; set; }

        // Configuración personalizada de crédito
        
        [Display(Name = "Perfil de Crédito Preferido")]
        public int? PerfilCreditoPreferidoId { get; set; }

        [Display(Name = "Tasa de Interés Mensual (%)")]
        [Range(0, 100, ErrorMessage = "La tasa debe estar entre 0% y 100%")]
        public decimal? TasaInteresMensualPersonalizada { get; set; }

        [Display(Name = "Gastos Administrativos (%)")]
        [Range(0, 100, ErrorMessage = "Los gastos deben estar entre 0% y 100%")]
        public decimal? GastosAdministrativosPersonalizados { get; set; }

        [Display(Name = "Cuotas Máximas")]
        [Range(1, 120, ErrorMessage = "Las cuotas deben estar entre 1 y 120")]
        public int? CuotasMaximasPersonalizadas { get; set; }

        [Display(Name = "Monto Mínimo ($)")]
        [MontoArgentino]
        public decimal? MontoMinimoPersonalizado { get; set; }

        [Display(Name = "Monto Máximo ($)")]
        [MontoArgentino]
        public decimal? MontoMaximoPersonalizado { get; set; }

        // Garante
        public int? GaranteId { get; set; }

        // Historial crediticio (solo lectura)
        public int CreditosTotales { get; set; }
        public int CreditosActivos { get; set; }
        public int CuotasImpagas { get; set; }
        /// <summary>Deuda fija en pesos (créditos en pesos fijos). No incluye los créditos en dólares.</summary>
        public decimal? MontoAdeudado { get; set; }
        /// <summary>Fase 4.4: deuda en dólares (US$) de los créditos referenciados en dólares, aparte de <see cref="MontoAdeudado"/>.</summary>
        public decimal MontoAdeudadoUsd { get; set; }

        // Scoring de comportamiento (solo lectura, se rellena/recalcula desde el servicio)
        public int PuntajeCliente { get; set; } = 0;
        public int AntiguedadDias { get; set; }
        public DateTime? UltimaVentaFecha { get; set; }
        public int CantidadComprasCliente { get; set; }
        public int CreditosEnTermino { get; set; }
        public int CreditosConAtraso { get; set; }

        /// <summary>True si existe historial de repago evaluable. Derivado, no se mapea.</summary>
        public bool TieneHistorialCredito => CreditosEnTermino > 0 || CreditosConAtraso > 0;

        /// <summary>True si tiene historial y no registra créditos con atraso. Derivado, no se mapea.</summary>
        public bool PagaCreditosEnTermino => TieneHistorialCredito && CreditosConAtraso == 0;

        // ALIASES PARA COMPATIBILIDAD CON CREATE.CSHTML
        // (que usa LugarTrabajo, IngresoMensual, TelefonoTrabajo)
        public string? LugarTrabajo 
        { 
            get => Empleador; 
            set => Empleador = value; 
        }

        public decimal? IngresoMensual 
        { 
            get => Sueldo; 
            set => Sueldo = value; 
        }

        public string? TelefonoTrabajo 
        { 
            get => TelefonoLaboral; 
            set => TelefonoLaboral = value; 
        }

        // Alias para Domicilio
        public string? Direccion => Domicilio;

        [Timestamp]
        public byte[]? RowVersion { get; set; }

        // Crédito disponible para listados (Cliente/Index). No se mapea desde la entidad:
        // lo completa el controller con ICreditoDisponibleService.CalcularDisponibleAsync,
        // la misma autoridad que ya usa la ficha del cliente (ClienteDetalleViewModel), para
        // no duplicar la regla de negocio de cálculo de cupo en dos lugares distintos.
        public decimal? CreditoDisponible { get; set; }
        public bool CreditoRequiereConfiguracion { get; set; }
        public string? CreditoMensajeError { get; set; }

        // Aptitud crediticia persistida (semáforo de Details), solo lectura para el listado:
        // permite avisar en Cliente/Index que un cupo "Disponible" no implica poder operar a
        // crédito. El mapeo inverso ViewModel→Cliente la ignora (no se edita desde formularios).
        public EstadoCrediticioCliente EstadoCrediticio { get; set; } = EstadoCrediticioCliente.NoEvaluado;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // Fecha de nacimiento: una fecha imposible (año 1233, futura) rompe la edad y las reglas de crédito.
            if (FechaNacimiento.HasValue)
            {
                var hoy = DateTime.UtcNow.Date;
                if (FechaNacimiento.Value.Date < new DateTime(1900, 1, 1) || FechaNacimiento.Value.Date > hoy)
                {
                    yield return new ValidationResult(
                        "La fecha de nacimiento debe estar entre el 01/01/1900 y hoy.",
                        new[] { nameof(FechaNacimiento) });
                }
            }

            // CUIL/CUIT por partes (DNI, LE y LC): vacío (o el 00…0 con que se guarda "sin cargar") no se valida; si se
            // cargó algo, el CUIL completo (prefijo + número + verificador) debe ser válido.
            var tipoDoc = TiposDocumentoIdentidad.BuscarODni(TipoDocumento);
            var modoCuil = TiposDocumentoIdentidad.ModoCuil(TipoDocumento);
            var cuilVacio = (string.IsNullOrEmpty(_cuilPrefijo) || _cuilPrefijo is "0" or "00")
                            && (string.IsNullOrEmpty(_cuilVerificador) || _cuilVerificador == "0");
            var cuil = modoCuil == ModoCuilDocumento.Partes
                ? CuilHelper.Componer(_cuilPrefijo, NumeroDocumento, _cuilVerificador, tipoDoc?.Minimo ?? 7)
                : null;
            if (!cuilVacio && cuil != null)
            {
                if (!CuilCuitArgentinoAttribute.PrefijoValido(cuil[..2]))
                {
                    yield return new ValidationResult(
                        "El prefijo del CUIL debe ser 20, 23, 24 o 27 (persona física).",
                        new[] { nameof(CuilPrefijo) });
                }
                else if (!CuilCuitArgentinoAttribute.EsValido(cuil))
                {
                    var correcto = CuilCuitArgentinoAttribute.CalcularVerificador(cuil[..10]);
                    yield return new ValidationResult(
                        $"El dígito verificador del CUIL no es válido para este {tipoDoc?.Abreviatura ?? "documento"} y prefijo (debería ser {correcto}).",
                        new[] { nameof(CuilVerificador) });
                }
            }

            // CUIL, CUIT o CDI cargado aparte (CI, Pasaporte, Documento extranjero): opcional; si se carga, 11 números con prefijo
            // y dígito verificador válidos (el CDI de AFIP usa el mismo verificador).
            if (modoCuil == ModoCuilDocumento.Libre && _cuilCuitLibre != null)
            {
                if (_cuilCuitLibre.Length != 11 || _cuilCuitLibre[0] == '0')
                {
                    yield return new ValidationResult(
                        "El CUIL, CUIT o CDI tiene 11 números y no empieza con 0. Ejemplo: 20123456786.",
                        new[] { nameof(CuilCuitLibre) });
                }
                else if (!CuilCuitArgentinoAttribute.PrefijoValido(_cuilCuitLibre[..2]))
                {
                    yield return new ValidationResult(
                        "El CUIL, CUIT o CDI empieza con 20, 23, 24, 27, 30, 33 o 34.",
                        new[] { nameof(CuilCuitLibre) });
                }
                else if (!CuilCuitArgentinoAttribute.EsValido(_cuilCuitLibre))
                {
                    yield return new ValidationResult(
                        $"El dígito verificador del CUIL, CUIT o CDI no es válido (debería ser {CuilCuitArgentinoAttribute.CalcularVerificador(_cuilCuitLibre[..10])}).",
                        new[] { nameof(CuilCuitLibre) });
                }
            }

            if (MontoMinimoPersonalizado.HasValue && MontoMaximoPersonalizado.HasValue
                && MontoMinimoPersonalizado.Value > MontoMaximoPersonalizado.Value)
            {
                yield return new ValidationResult(
                    "El monto mínimo no puede ser mayor al monto máximo.",
                    new[] { nameof(MontoMinimoPersonalizado) });
            }
        }

        private static string? NormalizeDigitsOrNull(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var digits = new string(value.Where(char.IsDigit).ToArray());
            return string.IsNullOrWhiteSpace(digits) ? null : digits;
        }
    }
}
