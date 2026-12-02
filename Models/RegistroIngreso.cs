using System;
using System.ComponentModel.DataAnnotations;

namespace ClubControlAcceso.Models
{
    public class RegistroIngreso
    {
        [Key]
        public int Id { get; set; }
        public int? SocioId { get; set; }
        public Socio? Socio { get; set; }

        public string NombrePersona { get; set; } = string.Empty;
        public DateTime FechaHora { get; set; } = DateTime.Now;
        public string TipoIngreso { get; set; } = "RFID";
        public bool Permitido { get; set; }
        public string Motivo { get; set; } = string.Empty;
        public bool SincronizadoSheets { get; set; } = false;
    }
}