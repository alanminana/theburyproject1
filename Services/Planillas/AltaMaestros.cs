using System.ComponentModel.DataAnnotations;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Resultado del alta de un registro: creado (con su Id), en conflicto (su código, CUIT o documento ya lo usa otro registro:
    /// no se crea ni se actualiza) o con error (no pasa el formulario del maestro).
    /// </summary>
    public sealed record ResultadoAlta(AccionImportacionItem Accion, int? EntidadId, string? Mensaje)
    {
        public bool Creado => Accion == AccionImportacionItem.Crear;

        internal static ResultadoAlta Alta(int id) => new(AccionImportacionItem.Crear, id, null);
        internal static ResultadoAlta Error(string mensaje) => new(AccionImportacionItem.Error, null, mensaje);
        internal static ResultadoAlta Conflicto(string mensaje) => new(AccionImportacionItem.Conflicto, null, mensaje);
    }

    /// <summary>
    /// El alta de cada maestro, la misma para la carga inicial (<c>--importar-maestros</c>) y para las filas que crean de «Subir
    /// planilla» (y las planillas de altas de antes): valida con el
    /// ViewModel del formulario (sus mismos atributos), controla la clave natural (código, CUIT real, tipo y número de documento) y
    /// crea con el <c>CreateAsync</c> del servicio canónico, igual que un alta manual. Una clave ya usada es un conflicto: nunca
    /// actualiza el registro que la tiene.
    /// <para>
    /// No abre transacciones ni atrapa los rechazos del servicio (<see cref="InvalidOperationException"/>): cada llamador decide
    /// qué hacer con la fila (la importación sigue con la siguiente; la planilla no crea ninguna).
    /// </para>
    /// </summary>
    public sealed class AltaMaestros
    {
        private readonly AppDbContext _db;
        private readonly ICategoriaService _categorias;
        private readonly IMarcaService _marcas;
        private readonly IProveedorService _proveedores;
        private readonly IProductoService _productos;
        private readonly IClienteService _clientes;
        private readonly IMapper _mapper;

        public AltaMaestros(
            AppDbContext db,
            ICategoriaService categorias,
            IMarcaService marcas,
            IProveedorService proveedores,
            IProductoService productos,
            IClienteService clientes,
            IMapper mapper)
        {
            _db = db;
            _categorias = categorias;
            _marcas = marcas;
            _proveedores = proveedores;
            _productos = productos;
            _clientes = clientes;
            _mapper = mapper;
        }

        /// <summary>Los errores del formulario: los atributos de validación del ViewModel, salvo los de <paramref name="ignorar"/>.</summary>
        public static IReadOnlyList<ValidationResult> ErroresDelFormulario(object viewModel, params string[] ignorar)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(viewModel, new ValidationContext(viewModel), errores, validateAllProperties: true);
            return errores.Where(e => !e.MemberNames.Any(m => ignorar.Contains(m))).ToList();
        }

        /// <summary>Los errores del formulario en una sola frase, con la propiedad de cada uno; null si no hay.</summary>
        public static string? Validar(object viewModel, params string[] ignorar)
        {
            var relevantes = ErroresDelFormulario(viewModel, ignorar);
            return relevantes.Count == 0
                ? null
                : string.Join(" ", relevantes.Select(e => $"[{string.Join(",", e.MemberNames)}] {e.ErrorMessage}"));
        }

        public async Task<ResultadoAlta> CategoriaAsync(CategoriaViewModel vm, string usuario, CancellationToken ct = default)
        {
            if (Validar(vm) is { } error)
                return ResultadoAlta.Error(error);
            if (await _db.Categorias.AnyAsync(c => c.Codigo == vm.Codigo && !c.IsDeleted, ct))
                return ResultadoAlta.Conflicto($"Ya existe una categoría con el código {vm.Codigo}.");

            // Igual que CategoriaController.Create: el formulario se copia campo a campo.
            var categoria = new Categoria
            {
                Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion, ParentId = vm.ParentId, Activo = vm.Activo,
                CreatedBy = usuario,
            };
            await _categorias.CreateAsync(categoria);
            return ResultadoAlta.Alta(categoria.Id);
        }

        public async Task<ResultadoAlta> MarcaAsync(MarcaViewModel vm, string usuario, CancellationToken ct = default)
        {
            if (Validar(vm) is { } error)
                return ResultadoAlta.Error(error);
            if (await _db.Marcas.AnyAsync(m => m.Codigo == vm.Codigo && !m.IsDeleted, ct))
                return ResultadoAlta.Conflicto($"Ya existe una marca con el código {vm.Codigo}.");

            // Igual que MarcaController.Create: el formulario se copia campo a campo.
            var marca = new Marca
            {
                Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion, PaisOrigen = vm.PaisOrigen, Activo = vm.Activo,
                CreatedBy = usuario,
            };
            await _marcas.CreateAsync(marca);
            return ResultadoAlta.Alta(marca.Id);
        }

        /// <summary>
        /// El CUIT provisional (DEC-07) no es una clave: no da conflicto. Quien llama decide si lo admite: la importación y «Subir
        /// planilla» sí (Q-43; un CUIT vacío se completa con el provisional); las planillas «Dar de alta» de antes, no (Q-15).
        /// </summary>
        public async Task<ResultadoAlta> ProveedorAsync(ProveedorViewModel vm, string usuario, CancellationToken ct = default)
        {
            if (Validar(vm) is { } error)
                return ResultadoAlta.Error(error);
            if (await _proveedores.ExistsCuitAsync(vm.Cuit))
                return ResultadoAlta.Conflicto("Ya existe un proveedor con ese CUIT.");

            var proveedor = _mapper.Map<Proveedor>(vm);
            proveedor.CreatedBy = usuario;
            await _proveedores.CreateAsync(proveedor);
            return ResultadoAlta.Alta(proveedor.Id);
        }

        /// <param name="unidadMedida">La unidad de medida, si se informa (si no, la del producto por defecto).</param>
        /// <param name="ignorar">Propiedades del formulario que no se validan (la importación admite un precio 0 con su motivo, DEC-04).</param>
        public async Task<ResultadoAlta> ProductoAsync(
            ProductoViewModel vm, string? unidadMedida, string usuario, string[] ignorar, CancellationToken ct = default)
        {
            if (Validar(vm, ignorar) is { } error)
                return ResultadoAlta.Error(error);
            if (await _productos.ExistsCodigoAsync(vm.Codigo))
                return ResultadoAlta.Conflicto($"Ya existe un producto con el código {vm.Codigo}.");

            var producto = _mapper.Map<Producto>(vm);
            producto.UnidadMedida = unidadMedida ?? producto.UnidadMedida;
            producto.CreatedBy = usuario;
            await _productos.ResolverIvaVentaAsync(producto);
            await _productos.CreateAsync(producto);
            return ResultadoAlta.Alta(producto.Id);
        }

        public async Task<ResultadoAlta> ClienteAsync(ClienteViewModel vm, string usuario, CancellationToken ct = default)
        {
            if (Validar(vm) is { } error)
                return ResultadoAlta.Error(error);

            var tipo = TiposDocumentoIdentidad.NormalizarTipo(vm.TipoDocumento) ?? vm.TipoDocumento;
            var numero = TiposDocumentoIdentidad.NormalizarNumero(tipo, vm.NumeroDocumento);
            var formas = TiposDocumentoIdentidad.FormasGuardadas(tipo, numero).ToList();
            if (await _db.Clientes.AnyAsync(c => !c.IsDeleted && c.TipoDocumento == tipo && formas.Contains(c.NumeroDocumento), ct))
                return ResultadoAlta.Conflicto("Ya existe un cliente con ese tipo y número de documento.");

            var cliente = _mapper.Map<Cliente>(vm);
            cliente.CreatedBy = usuario;
            // DEC-13: el alta canónica fija el puntaje 0, que da el límite inicial configurado; no se toca ningún límite.
            await _clientes.CreateAsync(cliente);
            return ResultadoAlta.Alta(cliente.Id);
        }
    }
}
