using System.ComponentModel.DataAnnotations;

namespace ClubControlAcceso.Models
{
    public class ConfiguracionClub
    {
        [Key]
        public int Id { get; set; } = 1;
        public string NombreClub { get; set; } = "MI CLUB DEPORTIVO";
        public string? RutaLogoClub { get; set; }
        public int DiasAvisoVencimiento { get; set; } = 5;
        public string? GoogleSheetId { get; set; }
        public string? RutaCredencialesGoogle { get; set; }
        public bool SincronizacionAutomaticaActiva { get; set; } = false;
        public int SegundosAperturaRele { get; set; } = 3;
    }
}