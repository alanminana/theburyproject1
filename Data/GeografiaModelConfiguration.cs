using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Data
{
    /// <summary>
    /// Lista oficial de provincias y localidades (Georef). Son tablas de lectura sin borrado lógico, como el catálogo de categorías
    /// de Mercado Libre: la descarga reemplaza las localidades enteras y actualiza los nombres de las provincias.
    /// </summary>
    internal static class GeografiaModelConfiguration
    {
        public static void ConfigurarGeografia(this ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ProvinciaOficial>(entity =>
            {
                entity.ToTable("ProvinciasOficiales");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(2).ValueGeneratedNever();
                // Sembradas: las listas de provincia funcionan sin Internet y en una base nueva.
                entity.HasData(ProvinciasArgentinas.Oficiales.Select(p => new ProvinciaOficial { Id = p.Codigo, Nombre = p.Nombre }));
            });

            modelBuilder.Entity<LocalidadOficial>(entity =>
            {
                entity.ToTable("LocalidadesOficiales");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).HasMaxLength(12).ValueGeneratedNever();
                entity.HasIndex(e => e.ProvinciaId);
                entity.HasOne<ProvinciaOficial>().WithMany().HasForeignKey(e => e.ProvinciaId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CatalogoGeograficoEstado>(entity =>
            {
                entity.ToTable("CatalogoGeograficoEstado", t =>
                    t.HasCheckConstraint("CK_CatalogoGeograficoEstado_FilaUnica", $"[Id] = {CatalogoGeograficoEstado.IdUnico}"));
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.HasData(new CatalogoGeograficoEstado { Id = CatalogoGeograficoEstado.IdUnico });
            });
        }
    }
}
