using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.CalidadDatos
{
    public sealed record ResultadoRevalidacion(int Revisados, int Abiertas, int Nuevas, int Resueltas)
    {
        public static readonly ResultadoRevalidacion Vacio = new(0, 0, 0, 0);

        public ResultadoRevalidacion Sumar(ResultadoRevalidacion otro) =>
            new(Revisados + otro.Revisados, Abiertas + otro.Abiertas, Nuevas + otro.Nuevas, Resueltas + otro.Resueltas);
    }

    /// <summary>
    /// Revalida registros de un maestro contra <see cref="CatalogoReglasCalidad"/> y deja <c>InconsistenciasDatos</c> en línea
    /// con lo encontrado: abre las nuevas, actualiza las que siguen y resuelve las que ya no aparecen. Nunca modifica el
    /// maestro. Un registro dado de baja resuelve todas las suyas.
    /// </summary>
    public static class RevalidadorCalidad
    {
        private static readonly string[] ReglasDuplicado =
        {
            "CLI-DOC-POSIBLE-DUPLICADO", "PRV-POSIBLE-DUPLICADO", "PRD-NOMBRE-REPETIDO", "PRD-CODBARRAS-DUPLICADO",
            "CAT-NOMBRE-DUPLICADO", "MAR-NOMBRE-DUPLICADO"
        };

        public static async Task<ResultadoRevalidacion> RevalidarAsync(
            AppDbContext db, EntidadMaestra entidad, IReadOnlyCollection<int> ids, OrigenInconsistencia origen,
            string? usuario, CancellationToken ct = default)
        {
            if (ids.Count == 0)
                return ResultadoRevalidacion.Vacio;

            var ctx = new ContextoEvaluacion();
            var objetivo = ids.ToHashSet();
            await CargarContextoAsync(db, entidad, objetivo, ctx, ct);

            var hallazgos = new Dictionary<(int Id, string Regla, string Campo), HallazgoCalidad>();
            var vigentes = new HashSet<int>();
            foreach (var (id, encontrados) in await EvaluarAsync(db, entidad, objetivo, ctx, ct))
            {
                vigentes.Add(id);
                foreach (var h in encontrados)
                    hallazgos.TryAdd((id, h.Regla, h.Campo), h);
            }

            var idsObjetivo = objetivo.ToList();
            var abiertas = await db.InconsistenciasDatos
                .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta && idsObjetivo.Contains(i.EntidadId))
                .ToListAsync(ct);

            var ahora = DateTime.UtcNow;
            var nuevas = 0;
            var resueltas = 0;
            foreach (var abierta in abiertas)
            {
                if (hallazgos.Remove((abierta.EntidadId, abierta.Regla, abierta.Campo), out var sigue))
                {
                    abierta.UltimaRevisionEn = ahora;
                    abierta.Detalle = sigue.Detalle ?? abierta.Detalle;
                    continue;
                }
                abierta.Estado = EstadoInconsistencia.Resuelta;
                abierta.ResueltaEn = ahora;
                abierta.ResueltaPor = usuario;
                abierta.UltimaRevisionEn = ahora;
                resueltas++;
            }

            foreach (var ((id, regla, campo), h) in hallazgos)
            {
                var definicion = CatalogoReglasCalidad.Buscar(regla);
                if (definicion == null || !vigentes.Contains(id))
                    continue;
                db.InconsistenciasDatos.Add(new InconsistenciaDato
                {
                    EntidadTipo = entidad,
                    EntidadId = id,
                    Regla = definicion.Codigo,
                    Campo = campo,
                    Gravedad = definicion.Gravedad,
                    Estado = EstadoInconsistencia.Abierta,
                    Origen = origen,
                    Detalle = h.Detalle ?? definicion.Descripcion,
                    DetectadaEn = ahora,
                    UltimaRevisionEn = ahora,
                });
                nuevas++;
            }

            await db.SaveChangesAsync(ct);
            var abiertasFinal = abiertas.Count - resueltas + nuevas;
            return new ResultadoRevalidacion(objetivo.Count, abiertasFinal, nuevas, resueltas);
        }

        /// <summary>
        /// Ids que hay que revalidar junto con los pedidos: los que comparten un duplicado con ellos (un cambio en uno abre o
        /// resuelve el del otro), los que tienen abierto un duplicado que ya no se sostiene y las subcategorías de una categoría.
        /// </summary>
        internal static async Task CargarContextoAsync(
            AppDbContext db, EntidadMaestra entidad, HashSet<int> objetivo, ContextoEvaluacion ctx, CancellationToken ct)
        {
            var conDuplicadoAbierto = await db.InconsistenciasDatos.AsNoTracking()
                .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta && ReglasDuplicado.Contains(i.Regla))
                .Select(i => new { i.EntidadId, i.Regla })
                .ToListAsync(ct);

            switch (entidad)
            {
                case EntidadMaestra.Cliente:
                {
                    var docs = await db.Clientes.AsNoTracking().Where(c => !c.IsDeleted)
                        .Select(c => new { c.Id, c.TipoDocumento, c.NumeroDocumento })
                        .ToListAsync(ct);
                    MarcarDuplicados(docs.Select(d => (d.Id, TiposDocumentoIdentidad.NumeroDePersona(d.TipoDocumento, d.NumeroDocumento))),
                        objetivo, ctx.Duplicados);
                    ctx.Geografia = await Geografia.CatalogoGeograficoCache.ObtenerAsync(db, ct);
                    break;
                }
                case EntidadMaestra.Proveedor:
                {
                    // Solo cuenta el grupo con algún CUIT provisional: con CUIT reales distintos pueden ser sucursales con
                    // CUIT propio, y el mismo CUIT real ya lo rechaza la base.
                    var proveedores = (await db.Proveedores.AsNoTracking().Where(p => !p.IsDeleted)
                            .Select(p => new { p.Id, p.RazonSocial, p.Cuit })
                            .ToListAsync(ct))
                        .Select(p => (p.Id, Clave: EvaluadorCalidad.TextoComparable(p.RazonSocial),
                            Provisional: ValoresProvisionales.EsCuitProvisional(p.Cuit)))
                        .ToList();
                    var conProvisional = proveedores.Where(p => p.Provisional).Select(p => p.Clave).ToHashSet(StringComparer.Ordinal);
                    MarcarDuplicados(proveedores.Where(p => conProvisional.Contains(p.Clave)).Select(p => (p.Id, (string?)p.Clave)),
                        objetivo, ctx.Duplicados);
                    break;
                }
                case EntidadMaestra.Producto:
                {
                    var nombres = await db.Productos.AsNoTracking().Where(p => !p.IsDeleted).Select(p => new { p.Id, p.Nombre }).ToListAsync(ct);
                    MarcarDuplicados(nombres.Select(n => (n.Id, (string?)EvaluadorCalidad.TextoComparable(n.Nombre))), objetivo, ctx.Duplicados);

                    var codigos = await db.Set<ProductoCaracteristica>().AsNoTracking()
                        .Where(c => !c.Producto.IsDeleted && c.Nombre == CodigoBarras.NombreCaracteristica)
                        .Select(c => new { c.ProductoId, c.Valor })
                        .ToListAsync(ct);
                    foreach (var c in codigos)
                    {
                        if (!ctx.CodigosBarrasPorProducto.TryGetValue(c.ProductoId, out var lista))
                            ctx.CodigosBarrasPorProducto[c.ProductoId] = lista = new List<string>();
                        lista.Add(c.Valor.Trim());
                    }
                    MarcarDuplicados(codigos.Where(c => CodigoBarras.EsValido(c.Valor)).Select(c => (c.ProductoId, (string?)c.Valor.Trim())),
                        objetivo, ctx.CodigoBarrasDuplicado);
                    break;
                }
                case EntidadMaestra.Categoria:
                {
                    var categorias = await db.Categorias.AsNoTracking().Where(c => !c.IsDeleted)
                        .Select(c => new { c.Id, c.Nombre, c.ParentId, c.Activo })
                        .ToListAsync(ct);
                    foreach (var c in categorias)
                        ctx.CategoriaActivaPorId[c.Id] = c.Activo;
                    objetivo.UnionWith(categorias.Where(c => c.ParentId is { } p && objetivo.Contains(p)).Select(c => c.Id));
                    MarcarDuplicados(categorias.Select(c => (c.Id, (string?)$"{c.ParentId}|{EvaluadorCalidad.TextoComparable(c.Nombre)}")),
                        objetivo, ctx.Duplicados);
                    break;
                }
                case EntidadMaestra.Marca:
                {
                    var marcas = await db.Marcas.AsNoTracking().Where(m => !m.IsDeleted).Select(m => new { m.Id, m.Nombre, m.ParentId }).ToListAsync(ct);
                    MarcarDuplicados(marcas.Select(m => (m.Id, (string?)$"{m.ParentId}|{EvaluadorCalidad.TextoComparable(m.Nombre)}")),
                        objetivo, ctx.Duplicados);
                    break;
                }
            }

            // Un duplicado abierto que ya no se sostiene (el otro registro cambió o se dio de baja) se revalida para resolverlo.
            // Los que siguen duplicados no cambian: no se reescriben en cada guardado de cualquier registro.
            objetivo.UnionWith(conDuplicadoAbierto
                .Where(d => !(d.Regla == "PRD-CODBARRAS-DUPLICADO" ? ctx.CodigoBarrasDuplicado : ctx.Duplicados).Contains(d.EntidadId))
                .Select(d => d.EntidadId));

            if (entidad == EntidadMaestra.Producto)
                foreach (var r in await OrigenesAsync(db, entidad, objetivo, ct))
                    ctx.OrigenPorId[r.Key] = r.Value;
        }

        /// <summary>Marca los ids cuya clave se repite y suma al objetivo a los que comparten clave con un id del objetivo.</summary>
        private static void MarcarDuplicados(IEnumerable<(int Id, string? Clave)> filas, HashSet<int> objetivo, HashSet<int> duplicados)
        {
            foreach (var grupo in filas.Where(f => !string.IsNullOrEmpty(f.Clave) && !f.Clave!.EndsWith('|'))
                         .GroupBy(f => f.Clave!, StringComparer.Ordinal)
                         .Where(g => g.Select(f => f.Id).Distinct().Count() > 1))
            {
                var idsGrupo = grupo.Select(f => f.Id).ToList();
                duplicados.UnionWith(idsGrupo);
                if (idsGrupo.Any(objetivo.Contains))
                    objetivo.UnionWith(idsGrupo);
            }
        }

        private static async Task<Dictionary<int, DatosOrigenRegistro>> OrigenesAsync(
            AppDbContext db, EntidadMaestra entidad, HashSet<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            var filas = await db.RegistrosOrigen.AsNoTracking()
                .Where(r => r.EntidadTipo == entidad && lista.Contains(r.EntidadId))
                .Select(r => new { r.EntidadId, r.DatosOrigen })
                .ToListAsync(ct);
            var resultado = new Dictionary<int, DatosOrigenRegistro>();
            foreach (var f in filas)
            {
                if (DatosOrigenRegistro.Leer(f.DatosOrigen) is { } datos)
                    resultado[f.EntidadId] = datos;
            }
            return resultado;
        }

        /// <summary>Evalúa los registros no dados de baja; los dados de baja (o inexistentes) no devuelven hallazgos.</summary>
        private static async Task<List<(int Id, List<HallazgoCalidad> Hallazgos)>> EvaluarAsync(
            AppDbContext db, EntidadMaestra entidad, HashSet<int> ids, ContextoEvaluacion ctx, CancellationToken ct)
        {
            var lista = ids.ToList();
            return entidad switch
            {
                EntidadMaestra.Cliente => (await db.Clientes.AsNoTracking().Where(c => !c.IsDeleted && lista.Contains(c.Id)).ToListAsync(ct))
                    .Select(c => (c.Id, EvaluadorCalidad.Cliente(c, ctx).ToList())).ToList(),
                EntidadMaestra.Proveedor => (await db.Proveedores.AsNoTracking().Where(p => !p.IsDeleted && lista.Contains(p.Id)).ToListAsync(ct))
                    .Select(p => (p.Id, EvaluadorCalidad.Proveedor(p, ctx).ToList())).ToList(),
                EntidadMaestra.Producto => (await db.Productos.AsNoTracking().Where(p => !p.IsDeleted && lista.Contains(p.Id)).ToListAsync(ct))
                    .Select(p => (p.Id, EvaluadorCalidad.Producto(p, ctx).ToList())).ToList(),
                EntidadMaestra.Categoria => (await db.Categorias.AsNoTracking().Where(c => !c.IsDeleted && lista.Contains(c.Id)).ToListAsync(ct))
                    .Select(c => (c.Id, EvaluadorCalidad.Categoria(c, ctx).ToList())).ToList(),
                EntidadMaestra.Marca => (await db.Marcas.AsNoTracking().Where(m => !m.IsDeleted && lista.Contains(m.Id)).ToListAsync(ct))
                    .Select(m => (m.Id, EvaluadorCalidad.Marca(m, ctx).ToList())).ToList(),
                _ => new List<(int, List<HallazgoCalidad>)>()
            };
        }
    }
}
