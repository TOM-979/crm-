using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRM7Canales.Models
{
    public class CampanaAdjunto
    {
        public int Id { get; set; }

        [Required]
        public int CampanaId { get; set; }

        [ForeignKey(nameof(CampanaId))]
        public Campana? Campana { get; set; }

        [Required]
        [StringLength(255)]
        public string ArchivoNombre { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string ArchivoRuta { get; set; } = string.Empty;

        [StringLength(150)]
        public string? ArchivoTipo { get; set; }

        public long TamanoBytes { get; set; }

        public DateTime FechaSubida { get; set; } = DateTime.Now;
    }
}