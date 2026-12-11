using CRM7Canales.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CRM7Canales.Models.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Contacto> Contactos { get; set; }

        public DbSet<Segmento> Segmentos { get; set; }

        public DbSet<Campana> Campanas { get; set; }

        public DbSet<CampanaAdjunto> CampanaAdjuntos { get; set; }

        public DbSet<PlantillaMensaje> PlantillasMensajes { get; set; }

        public DbSet<MensajeEnviado> MensajesEnviados { get; set; }

        public DbSet<Automatizacion> Automatizaciones { get; set; }

        public DbSet<CotizacionRecibida> CotizacionesRecibidas { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<CampanaAdjunto>()
                .HasOne(a => a.Campana)
                .WithMany(c => c.Adjuntos)
                .HasForeignKey(a => a.CampanaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<CotizacionRecibida>(cotizacion =>
            {
                cotizacion.HasOne(c => c.Contacto)
                    .WithMany()
                    .HasForeignKey(c => c.ContactoId)
                    .OnDelete(DeleteBehavior.SetNull);

                cotizacion.HasIndex(c => new { c.ErpId, c.Fecha }).IsUnique();

                cotizacion.Property(c => c.TotalUsd).HasPrecision(18, 2);
            });
        }
    }
}