
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    public class Campana
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Nombre { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Canal { get; set; } = "WhatsApp";

        [Required]
        public string Mensaje { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Segmento { get; set; }

        [StringLength(30)]
        public string Estado { get; set; } = "Borrador";

        public DateTime FechaCreacion { get; set; } = DateTime.Now;

        public DateTime? FechaProgramada { get; set; }

        public DateTime? FechaEnvio { get; set; }

        public int? PlantillaMensajeId { get; set; }

        public PlantillaMensaje? PlantillaMensaje { get; set; }

        // Archivo adjunto anterior (se conserva por compatibilidad)
        [StringLength(255)]
        public string? ArchivoNombre { get; set; }

        [StringLength(500)]
        public string? ArchivoRuta { get; set; }

        [StringLength(150)]
        public string? ArchivoTipo { get; set; }

        // NUEVO: varios archivos por campaña
        public ICollection<CampanaAdjunto> Adjuntos { get; set; }
            = new List<CampanaAdjunto>();
    }
}
