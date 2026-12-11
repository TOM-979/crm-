using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    public class MensajeEnviado
    {
        public int Id { get; set; }

        public int ContactoId { get; set; }

        public int CampanaId { get; set; }

        [StringLength(30)]
        public string Canal { get; set; } = "WhatsApp";

        public string Mensaje { get; set; } = string.Empty;

        [StringLength(30)]
        public string Estado { get; set; } = "Pendiente";

        public string? Respuesta { get; set; }

        public DateTime? FechaEnvio { get; set; }

        public Contacto? Contacto { get; set; }

        public Campana? Campana { get; set; }
    }
}