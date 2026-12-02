using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Fase 4: cualquier lector que NO pidió expresamente créditos en dólares no los ve. Se aplica con un filtro de consulta con nombre
    /// sobre el crédito y todo lo que cuelga de él (cuotas, cobros, punitorios, acuerdos, alertas, contratos), de modo que ningún
    /// importe en dólares puede leerse como pesos por omisión, ni siquiera desde una consulta nueva. Para los créditos en pesos
    /// (todos los existentes) la condición es siempre verdadera: mismos resultados que antes.
    /// <para>
    /// El código que sí maneja créditos en dólares lo declara con <see cref="ConCreditosEnDolares{T}"/> y figura en
    /// <c>LectoresDeDeudaEnDolares</c> (lo verifica una prueba de arquitectura).
    /// </para>
    /// </summary>
    public static class CreditosDolaresModelConfiguration
    {
        public const string FiltroSoloPesosFijos = "SoloPesosFijos";

        /// <summary>Opt-in explícito: incluye también los créditos en dólares (y sus cuotas, cobros, etc.) en esta consulta.</summary>
        public static IQueryable<T> ConCreditosEnDolares<T>(this IQueryable<T> consulta) where T : class =>
            consulta.IgnoreQueryFilters([FiltroSoloPesosFijos]);

        /// <summary>
        /// Ignora TODOS los filtros (borrado lógico incluido) y por lo tanto también incluye los créditos en dólares. Es la forma explícita de
        /// lo que antes era <c>IgnoreQueryFilters()</c> sobre estas entidades: el nombre deja dicho que ya no es inocuo. Solo para
        /// conteos, numeración y comprobaciones de existencia; una prueba de arquitectura prohíbe el <c>IgnoreQueryFilters()</c> pelado
        /// sobre las entidades protegidas.
        /// </summary>
        public static IQueryable<T> ConEliminadosYCreditosEnDolares<T>(this IQueryable<T> consulta) where T : class =>
            consulta.IgnoreQueryFilters();

        internal static void ConfigurarCreditosDolares(this ModelBuilder modelBuilder)
        {
            const ModalidadCredito pesos = ModalidadCredito.PesosFijos;

            Agregar<Credito>(modelBuilder, c => c.Modalidad == pesos);
            Agregar<Cuota>(modelBuilder, c => c.Credito.Modalidad == pesos);
            Agregar<PagoCuota>(modelBuilder, p => p.Cuota.Credito.Modalidad == pesos);
            Agregar<PunitorioAplicado>(modelBuilder, p => p.Cuota.Credito.Modalidad == pesos);
            Agregar<AcuerdoPago>(modelBuilder, a => a.Credito == null || a.Credito.Modalidad == pesos);
            Agregar<AlertaCobranza>(modelBuilder, a => a.Credito == null || a.Credito.Modalidad == pesos);
            Agregar<ContratoVentaCredito>(modelBuilder, c => c.Credito.Modalidad == pesos);
            Agregar<AcuerdoPagoCuotaCubierta>(modelBuilder, c => c.Cuota == null || c.Cuota.Credito.Modalidad == pesos);
        }

        /// <summary>EF no admite mezclar un filtro anónimo con uno con nombre: el filtro existente (borrado lógico) pasa a llamarse «Eliminado».</summary>
        private static void Agregar<T>(ModelBuilder modelBuilder, System.Linq.Expressions.Expression<Func<T, bool>> soloPesos) where T : class
        {
            var entidad = modelBuilder.Entity<T>();
            var anonimo = entidad.Metadata.GetDeclaredQueryFilters().FirstOrDefault(f => f.Key is null);
            if (anonimo is not null)
            {
                entidad.HasQueryFilter((System.Linq.Expressions.LambdaExpression?)null);
                entidad.HasQueryFilter("Eliminado", (System.Linq.Expressions.Expression<Func<T, bool>>)anonimo.Expression!);
            }

            entidad.HasQueryFilter(FiltroSoloPesosFijos, soloPesos);
        }
    }
}
