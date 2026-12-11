using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    public class Automatizacion
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(50)]
        public string Disparador { get; set; } = "Nuevo contacto";

        [StringLength(50)]
        public string Accion { get; set; } = "Enviar mensaje";

        public string? Condicion { get; set; }

        public string? Mensaje { get; set; }

        [StringLength(30)]
        public string Canal { get; set; } = "WhatsApp";

        public bool Activa { get; set; } = true;

        public DateTime FechaCreacion { get; set; } = DateTime.Now;
    }
}