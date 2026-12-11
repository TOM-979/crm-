
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CRM7Canales.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CRM7Canales.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/n8n")]
    public class N8nController : Controller
    {
        private readonly N8nService _n8n;

        private const long MaximoArchivoBytes = 10 * 1024 * 1024;

        private static readonly string[] TiposPermitidos =
        {
            "image/jpeg", "image/png", "image/webp",
            "video/mp4",
            "application/pdf",
            "application/msword",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "application/vnd.ms-excel",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "text/plain",
            "audio/mpeg", "audio/mp4", "audio/aac",
            "audio/ogg", "audio/wav", "audio/amr", "audio/3gpp"
        };

        private static readonly string[] ExtensionesPermitidas =
        {
            ".jpg", ".jpeg", ".png", ".webp", ".mp4",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt",
            ".mp3", ".m4a", ".aac", ".ogg", ".wav", ".amr", ".3gp"
        };

        public N8nController(N8nService n8n)
        {
            _n8n = n8n;
        }

        public class MensajeJsonRequest
        {
            public string Telefono { get; set; } = "";
            public string Mensaje { get; set; } = "";
        }

        public class MensajeRequest
        {
            public string Telefono { get; set; } = "";
            public string Mensaje { get; set; } = "";
            public IFormFile? Archivo { get; set; }
        }

        [HttpGet("/N8n/Enviar")]
        public IActionResult MostrarFormulario()
        {
            return View("~/Views/N8n/Enviar.cshtml");
        }

        [HttpPost("enviar")]
        [Consumes("application/json")]
        public Task<IActionResult> EnviarJson(
            [FromBody] MensajeJsonRequest request,
            CancellationToken cancellationToken)
        {
            return ProcesarEnvioAsync(
                request?.Telefono ?? "",
                request?.Mensaje ?? "",
                null,
                cancellationToken);
        }

        [HttpPost("enviar")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaximoArchivoBytes + 1024 * 1024)]
        public Task<IActionResult> EnviarFormulario(
            [FromForm] MensajeRequest request,
            CancellationToken cancellationToken)
        {
            return ProcesarEnvioAsync(
                request?.Telefono ?? "",
                request?.Mensaje ?? "",
                request?.Archivo,
                cancellationToken);
        }

        private async Task<IActionResult> ProcesarEnvioAsync(
            string telefono,
            string mensaje,
            IFormFile? archivo,
            CancellationToken cancellationToken)
        {
            telefono = telefono.Trim();
            mensaje = mensaje.Trim();

            if (!Regex.IsMatch(telefono, @"^\d{8,15}$"))
            {
                return BadRequest(new
                {
                    error = "Ingresa un teléfono válido con código de país, solo números."
                });
            }

            if (mensaje.Length > 4000)
            {
                return BadRequest(new
                {
                    error = "El mensaje no puede superar los 4000 caracteres."
                });
            }

            bool tieneArchivo = archivo is { Length: > 0 };

            if (string.IsNullOrWhiteSpace(mensaje) && !tieneArchivo)
            {
                return BadRequest(new
                {
                    error = "Escribe un mensaje o adjunta un archivo."
                });
            }

            if (tieneArchivo)
            {
                if (archivo!.Length > MaximoArchivoBytes)
                {
                    return BadRequest(new
                    {
                        error = "El archivo supera el límite de 10 MB."
                    });
                }

                string extension = Path.GetExtension(archivo.FileName)
                    .ToLowerInvariant();

                if (!ExtensionesPermitidas.Contains(extension))
                {
                    return BadRequest(new
                    {
                        error = "Tipo de archivo no permitido."
                    });
                }

                if (!TiposPermitidos.Contains(
                    archivo.ContentType,
                    StringComparer.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        error = "El tipo MIME del archivo no está permitido."
                    });
                }
            }

            try
            {
                await _n8n.EnviarWhatsApp(
                    telefono,
                    mensaje,
                    tieneArchivo ? archivo : null,
                    cancellationToken);

                return Ok(new
                {
                    exitoso = true,
                    mensaje = "Solicitud enviada a n8n. Comprueba la ejecución y el estado de entrega en WhatsApp."
                });
            }
            catch (HttpRequestException ex)
            {
                return StatusCode(502, new
                {
                    error = "No se pudo completar la solicitud a n8n.",
                    detalle = ex.Message
                });
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                return StatusCode(504, new
                {
                    error = "n8n tardó demasiado en responder."
                });
            }
            catch (InvalidOperationException ex)
            {
                return StatusCode(500, new
                {
                    error = "Error de configuración de n8n.",
                    detalle = ex.Message
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
