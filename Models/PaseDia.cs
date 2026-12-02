using System;
using System.ComponentModel.DataAnnotations;

namespace ClubControlAcceso.Models
{
    public class PaseDia
    {
        [Key]
        public int Id { get; set; }

        public DateTime FechaHora { get; set; } = DateTime.Now;
        public DateTime FechaValidez { get; set; } = DateTime.Today;

        public string? Visitante { get; set; }
        public string? Dni { get; set; }
        public string Genero { get; set; } = "No especificado";

        public decimal Monto { get; set; }
        public string MetodoPago { get; set; } = "Efectivo";
    }
}