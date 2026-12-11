using System.ComponentModel.DataAnnotations;

namespace CRM7Canales.Models
{
    // Cotización de la web Tu Plus ya importada desde el ERP.
    public class CotizacionRecibida
    {
        public int Id { get; set; }

        public int ErpId { get; set; }

        // Queda en null si se borra el contacto: así la cotización no vuelve a crearlo.
        public int? ContactoId { get; set; }

        public Contacto? Contacto { get; set; }

        // Quién la envió, tal como lo escribió (puede diferir del contacto al que se unió).
        [StringLength(120)]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(160)]
        public string Email { get; set; } = string.Empty;

        [StringLength(30)]
        public string Telefono { get; set; } = string.Empty;

        [StringLength(120)]
        public string Proyecto { get; set; } = string.Empty;

        public decimal TotalUsd { get; set; }

        // Fecha de envío, en UTC.
        public DateTime Fecha { get; set; }
    }
}
