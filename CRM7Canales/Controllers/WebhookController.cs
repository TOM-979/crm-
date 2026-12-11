
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CRM7Canales.Controllers
{
    [ApiController]
    [Route("webhook/whatsapp")]
    public class WebhookController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<WebhookController> _logger;

        public WebhookController(
            IConfiguration configuration,
            ILogger<WebhookController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        // Meta utiliza este GET para verificar el webhook
        [HttpGet]
        public IActionResult Verificar()
        {
            var modo = Request.Query["hub.mode"].ToString();
            var token = Request.Query["hub.verify_token"].ToString();
            var challenge = Request.Query["hub.challenge"].ToString();

            var tokenConfigurado =
                _configuration["WhatsApp:WebhookVerifyToken"];

            _logger.LogInformation(
                "Verificando webhook de WhatsApp. Modo: {Modo}",
                modo);

            if (modo == "subscribe" &&
                !string.IsNullOrWhiteSpace(tokenConfigurado) &&
                token == tokenConfigurado &&
                !string.IsNullOrWhiteSpace(challenge))
            {
                _logger.LogInformation(
                    "Verificación del webhook completada.");

                return Content(challenge, "text/plain");
            }

            _logger.LogWarning(
                "Falló la verificación del webhook. Revisa el modo y el token.");

            return Unauthorized();
        }

        // Meta envía aquí las notificaciones de WhatsApp
        [HttpPost]
        [RequestSizeLimit(4_000_000)]
        public async Task<IActionResult> Recibir()
        {
            // La firma se calcula sobre los bytes exactos que llegaron.
            using var memoria = new MemoryStream();
            await Request.Body.CopyToAsync(memoria);
            var contenido = memoria.ToArray();

            if (!FirmaValida(contenido))
            {
                _logger.LogWarning(
                    "Webhook de WhatsApp rechazado: firma ausente o no válida, o falta WhatsApp:AppSecret.");

                return Unauthorized();
            }

            try
            {
                using var json = JsonDocument.Parse(contenido);

                // No se registra el contenido: incluye teléfonos y mensajes.
                _logger.LogInformation(
                    "Webhook de WhatsApp recibido ({Bytes} bytes).",
                    contenido.Length);

                return Ok();
            }
            catch (JsonException)
            {
                _logger.LogWarning(
                    "Meta envió un webhook con JSON inválido.");

                return BadRequest();
            }
        }

        // Meta firma cada aviso con el App Secret: "X-Hub-Signature-256: sha256=<hex>".
        // Sin App Secret configurado no se acepta ningún aviso.
        private bool FirmaValida(byte[] contenido)
        {
            const string prefijo = "sha256=";

            var secreto = _configuration["WhatsApp:AppSecret"];
            var cabecera = Request.Headers["X-Hub-Signature-256"].ToString();

            if (string.IsNullOrWhiteSpace(secreto) ||
                !cabecera.StartsWith(prefijo, StringComparison.Ordinal))
            {
                return false;
            }

            byte[] recibida;

            try
            {
                recibida = Convert.FromHexString(cabecera.AsSpan(prefijo.Length));
            }
            catch (FormatException)
            {
                return false;
            }

            var esperada = HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(secreto), contenido);

            // Comparación en tiempo constante.
            return CryptographicOperations.FixedTimeEquals(recibida, esperada);
        }
    }
}
