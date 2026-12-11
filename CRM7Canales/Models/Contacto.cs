using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    public class Contacto
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Apellido { get; set; }

        [StringLength(20)]
        public string? Telefono { get; set; }

        [EmailAddress]
        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(100)]
        public string? Empresa { get; set; }

        [StringLength(50)]
        public string? Segmento { get; set; }

        [StringLength(50)]
        public string Estado { get; set; } = "Activo";

        public bool AceptaComunicaciones { get; set; } = false;

        // "Interesado" o "Cliente"; vacío en los contactos que no vienen de la web.
        [StringLength(20)]
        public string? Tipo { get; set; }

        public DateTime FechaRegistro { get; set; } = DateTime.Now;
    }
}