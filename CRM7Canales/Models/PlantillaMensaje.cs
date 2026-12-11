using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    public class PlantillaMensaje
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        public string Contenido { get; set; } = string.Empty;

        [StringLength(30)]
        public string Canal { get; set; } = "WhatsApp";

        [StringLength(30)]
        public string Estado { get; set; } = "Activa";

        public DateTime FechaCreacion { get; set; } = DateTime.Now;
    }
}