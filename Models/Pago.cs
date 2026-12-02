using System;
using System.ComponentModel.DataAnnotations;

namespace ClubControlAcceso.Models
{
    public class Pago
    {
        [Key]
        public int Id { get; set; }
        public int SocioId { get; set; }
        public Socio Socio { get; set; } = null!;

        public DateTime FechaPago { get; set; } = DateTime.Now;
        public DateTime NuevoVencimiento { get; set; }
        public decimal Monto { get; set; }
        public string MetodoPago { get; set; } = "Efectivo";
        public string? Observaciones { get; set; }
        public bool SincronizadoSheets { get; set; } = false;
    }
}