
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Http;

namespace CRM7Canales.Services
{
    public class N8nService
    {
        private readonly HttpClient _http;
        private readonly IConfiguration _config;

        public N8nService(
            HttpClient http,
            IConfiguration config)
        {
            _http = http;
            _config = config;
        }

        // =====================================================
        // OBTENER WEBHOOK DE WHATSAPP
        // =====================================================
        private Uri ObtenerWebhook()
        {
            string? url = _config["N8n:WebhookUrl"];

            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                 uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    "La URL del webhook de WhatsApp no está configurada correctamente.");
            }

            return uri;
        }

        // =====================================================
        // OBTENER WEBHOOK DE EMAIL
        // =====================================================
        private Uri ObtenerWebhookEmail()
        {
            string? url = _config["N8n:WebhookEmailUrl"];

            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                 uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new InvalidOperationException(
                    "La URL del webhook de Email no está configurada correctamente.");
            }

            return uri;
        }

        // =====================================================
        // ENVÍO INDIVIDUAL DE WHATSAPP
        // =====================================================
        public async Task EnviarWhatsApp(
            string telefono,
            string mensaje,
            IFormFile? archivo,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(telefono))
                throw new ArgumentException(
                    "El teléfono es obligatorio.");

            var datos = new Dictionary<string, object?>
            {
                ["telefono"] = telefono.Trim(),
                ["mensaje"] = mensaje?.Trim() ?? string.Empty
            };

            if (archivo != null && archivo.Length > 0)
            {
                using var memoria = new MemoryStream();

                await archivo.CopyToAsync(
                    memoria,
                    cancellationToken);

                datos["archivo"] = new
                {
                    nombre = Path.GetFileName(archivo.FileName),
                    tipo = archivo.ContentType,
                    extension = Path.GetExtension(archivo.FileName)
                        .ToLowerInvariant(),
                    tamanoBytes = archivo.Length,
                    contenidoBase64 =
                        Convert.ToBase64String(memoria.ToArray())
                };
            }

            using var respuesta = await _http.PostAsJsonAsync(
                ObtenerWebhook(),
                datos,
                cancellationToken);

            string detalle =
                await respuesta.Content.ReadAsStringAsync(
                    cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"n8n devolvió HTTP {(int)respuesta.StatusCode}: {detalle}");
            }
        }

        // =====================================================
        // CAMPAÑA MASIVA DE WHATSAPP
        // =====================================================
        public async Task EnviarCampanaWhatsAppAsync(
            List<MensajeCampanaN8n> mensajes,
            List<ArchivoCampanaN8n> archivos,
            CancellationToken cancellationToken = default)
        {
            if (mensajes == null || mensajes.Count == 0)
            {
                throw new InvalidOperationException(
                    "No hay contactos para enviar la campaña.");
            }

            archivos ??= new List<ArchivoCampanaN8n>();

            var datos = new Dictionary<string, object?>
            {
                ["contactos"] = mensajes.Select(x => new
                {
                    telefono = x.Telefono,
                    nombre = x.Nombre,
                    apellido = x.Apellido,
                    mensaje = x.Mensaje
                }).ToList(),

                ["mensaje"] = mensajes.First().Mensaje,

                ["archivos"] = archivos.Select(a => new
                {
                    nombre = a.Nombre,
                    tipo = a.Tipo,
                    extension = a.Extension,
                    tamanoBytes = a.TamanoBytes,
                    contenidoBase64 = a.ContenidoBase64
                }).ToList(),

                ["executionMode"] = "campaign"
            };

            using var respuesta = await _http.PostAsJsonAsync(
                ObtenerWebhook(),
                datos,
                cancellationToken);

            string detalle =
                await respuesta.Content.ReadAsStringAsync(
                    cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"n8n devolvió HTTP {(int)respuesta.StatusCode}: {detalle}");
            }
        }

        // =====================================================
        // CAMPAÑA MASIVA DE CORREO ELECTRÓNICO
        // CON ARCHIVOS ADJUNTOS
        // =====================================================
        public async Task EnviarCampanaEmailAsync(
            List<ContactoCampanaEmailN8n> contactos,
            string asunto,
            string mensaje,
            CancellationToken cancellationToken = default,
            List<ArchivoCampanaN8n>? archivos = null)
        {
            if (contactos == null || contactos.Count == 0)
            {
                throw new InvalidOperationException(
                    "No hay contactos para enviar la campaña.");
            }

            if (string.IsNullOrWhiteSpace(asunto))
            {
                throw new InvalidOperationException(
                    "El asunto del correo es obligatorio.");
            }

            if (string.IsNullOrWhiteSpace(mensaje))
            {
                throw new InvalidOperationException(
                    "El mensaje del correo es obligatorio.");
            }

            if (contactos.Any(x =>
                string.IsNullOrWhiteSpace(x.Email)))
            {
                throw new InvalidOperationException(
                    "Uno o más contactos no tienen correo electrónico.");
            }

            archivos ??= new List<ArchivoCampanaN8n>();

            // Validar archivos adjuntos.
            foreach (var archivo in archivos)
            {
                if (string.IsNullOrWhiteSpace(
                    archivo.ContenidoBase64))
                {
                    throw new InvalidOperationException(
                        $"El archivo {archivo.Nombre} no tiene contenido.");
                }

                if (archivo.TamanoBytes > 0 &&
                    archivo.TamanoBytes > 15 * 1024 * 1024)
                {
                    throw new InvalidOperationException(
                        $"El archivo {archivo.Nombre} supera el límite permitido de 15 MB.");
                }
            }

            // Preparar información para n8n.
            var datos = new
            {
                contactos = contactos.Select(x => new
                {
                    email = x.Email.Trim(),
                    nombre = x.Nombre ?? string.Empty,
                    apellido = x.Apellido ?? string.Empty
                }).ToList(),

                asunto = asunto.Trim(),

                mensaje = mensaje,

                archivos = archivos.Select(a => new
                {
                    nombre = Path.GetFileName(a.Nombre),
                    tipo = string.IsNullOrWhiteSpace(a.Tipo)
                        ? "application/octet-stream"
                        : a.Tipo,
                    extension = a.Extension,
                    tamanoBytes = a.TamanoBytes,
                    contenidoBase64 = a.ContenidoBase64
                }).ToList(),

                executionMode = "email-campaign"
            };

            // Enviar datos al webhook de correo.
            using var respuesta = await _http.PostAsJsonAsync(
                ObtenerWebhookEmail(),
                datos,
                cancellationToken);

            string detalle =
                await respuesta.Content.ReadAsStringAsync(
                    cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"n8n devolvió HTTP {(int)respuesta.StatusCode}: {detalle}");
            }
        }
    }

    // =========================================================
    // MODELO DE MENSAJES PARA WHATSAPP
    // =========================================================
    public class MensajeCampanaN8n
    {
        public string Telefono { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public string Apellido { get; set; } = string.Empty;

        public string Mensaje { get; set; } = string.Empty;
    }

    // =========================================================
    // MODELO DE ARCHIVOS PARA WHATSAPP Y EMAIL
    // =========================================================
    public class ArchivoCampanaN8n
    {
        public string Nombre { get; set; } = string.Empty;

        public string Tipo { get; set; } =
            "application/octet-stream";

        public string Extension { get; set; } = string.Empty;

        public long TamanoBytes { get; set; }

        public string ContenidoBase64 { get; set; } =
            string.Empty;
    }

    // =========================================================
    // MODELO DE CONTACTOS PARA CAMPAÑAS DE EMAIL
    // =========================================================
    public class ContactoCampanaEmailN8n
    {
        public string Email { get; set; } = string.Empty;

        public string Nombre { get; set; } = string.Empty;

        public string Apellido { get; set; } = string.Empty;
    }
}
