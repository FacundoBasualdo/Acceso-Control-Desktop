using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClubControlAcceso.Models
{
    public class Socio
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        public string Apellido { get; set; } = string.Empty;

        [Required]
        public string Dni { get; set; } = string.Empty;

        public string? Email { get; set; }
        public string? Telefono { get; set; }
        public string Genero { get; set; } = "No especificado";
        public string Categoria { get; set; } = "Activo";
        public string Actividad { get; set; } = "General";
        public string? RutaFoto { get; set; }
        public string? CodigoRfid { get; set; }
        public bool Activo { get; set; } = true;
        public string Rol { get; set; } = "Socio";

        // Nullable: null indica socio recién dado de alta sin cuota abonada todavía
        public DateTime? FechaVencimientoCuota { get; set; } = null;
        public DateTime FechaAlta { get; set; } = DateTime.Now;

        // Vinculación Tutor -> Hijos/Familiares
        public int? TutorId { get; set; }

        [ForeignKey("TutorId")]
        public Socio? Tutor { get; set; }

        public ICollection<Socio> Vinculados { get; set; } = new List<Socio>();
        public ICollection<Pago> Pagos { get; set; } = new List<Pago>();

        [NotMapped]
        public string NombreCompleto => $"{Nombre} {Apellido}";

        [NotMapped]
        public int DiasRestantes => FechaVencimientoCuota.HasValue
            ? (FechaVencimientoCuota.Value.Date - DateTime.Today).Days
            : -999;

        [NotMapped]
        public bool TieneCuotaAlDia => Activo && FechaVencimientoCuota.HasValue && DiasRestantes >= 0;

        public bool EstaPorVencer(int diasAviso) => TieneCuotaAlDia && DiasRestantes <= diasAviso;

        [NotMapped]
        public string TextoEstado
        {
            get
            {
                if (!Activo) return "INACTIVO";
                if (!FechaVencimientoCuota.HasValue) return "SIN CUOTA ACTIVA";
                if (!TieneCuotaAlDia) return $"VENCIDA ({FechaVencimientoCuota.Value:dd/MM/yyyy})";
                if (DiasRestantes == 0) return "VENCE HOY";
                if (DiasRestantes <= 5) return $"VENCE EN {DiasRestantes} DÍA(S)";
                return $"AL DÍA ({FechaVencimientoCuota.Value:dd/MM/yyyy})";
            }
        }

        [NotMapped]
        public string ColorBadge => !TieneCuotaAlDia ? "#DC2626" : (DiasRestantes <= 5 ? "#D97706" : "#16A34A");
    }
}