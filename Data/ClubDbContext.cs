using ClubControlAcceso.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;

namespace ClubControlAcceso.Data
{
    public class ClubDbContext : DbContext
    {
        public DbSet<Socio> Socios => Set<Socio>();
        public DbSet<Pago> Pagos => Set<Pago>();
        public DbSet<RegistroIngreso> Ingresos => Set<RegistroIngreso>();
        public DbSet<ConfiguracionClub> Configuracion => Set<ConfiguracionClub>();
        public DbSet<PaseDia> PasesDia => Set<PaseDia>();

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            string carpetaDatos = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ClubControlAcceso");
            Directory.CreateDirectory(carpetaDatos);

            string rutaDb = Path.Combine(carpetaDatos, "club.db");
            options.UseSqlite($"Data Source={rutaDb}");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Socio>().HasIndex(s => s.Dni).IsUnique();
            modelBuilder.Entity<Socio>().HasIndex(s => s.CodigoRfid);

            modelBuilder.Entity<Socio>()
                .HasOne(s => s.Tutor)
                .WithMany(t => t.Vinculados)
                .HasForeignKey(s => s.TutorId)
                .OnDelete(DeleteBehavior.Restrict);
        }

        public void Inicializar()
        {
            Database.EnsureCreated();
            Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
            Database.ExecuteSqlRaw("PRAGMA synchronous=NORMAL;");

            if (Configuracion.Find(1) == null)
            {
                Configuracion.Add(new ConfiguracionClub { Id = 1 });
                SaveChanges();
            }
        }
    }
}