
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CRM7Canales.Services
{
    public class WhatsAppService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<WhatsAppService> _logger;

        public WhatsAppService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<WhatsAppService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<WhatsAppResultado> EnviarMensajeAsync(
            string telefono,
            string mensaje)
        {
            try
            {
                var baseUrl = _configuration["WhatsApp:BaseUrl"];
                var apiVersion = _configuration["WhatsApp:ApiVersion"];
                var phoneNumberId = _configuration["WhatsApp:PhoneNumberId"];
                var accessToken = _configuration["WhatsApp:AccessToken"];

                if (string.IsNullOrWhiteSpace(phoneNumberId) ||
                    phoneNumberId.StartsWith("AQUI_"))
                {
                    return Error("Configura el Phone Number ID de Meta.");
                }

                if (string.IsNullOrWhiteSpace(accessToken) ||
                    accessToken.StartsWith("AQUI_"))
                {
                    return Error("Configura el Access Token de Meta.");
                }

                if (string.IsNullOrWhiteSpace(baseUrl) ||
                    string.IsNullOrWhiteSpace(apiVersion))
                {
                    return Error("Falta configurar BaseUrl o ApiVersion.");
                }

                if (string.IsNullOrWhiteSpace(telefono))
                {
                    return Error("Ingresa el teléfono del destinatario.");
                }

                if (string.IsNullOrWhiteSpace(mensaje))
                {
                    return Error("Escribe el mensaje que deseas enviar.");
                }

                telefono = NormalizarTelefono(telefono);

                if (telefono.Length < 8)
                {
                    return Error(
                        "El teléfono parece incorrecto. Incluye el código de país.");
                }

                var url =
                    $"{baseUrl.TrimEnd('/')}/{apiVersion}/{phoneNumberId}/messages";

                var contenido = new
                {
                    messaging_product = "whatsapp",
                    recipient_type = "individual",
                    to = telefono,
                    type = "text",
                    text = new
                    {
                        preview_url = false,
                        body = mensaje
                    }
                };

                var json = JsonSerializer.Serialize(contenido);

                using var request = new HttpRequestMessage(
                    HttpMethod.Post, url);

                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", accessToken);

                request.Content = new StringContent(
                    json, Encoding.UTF8, "application/json");

                using var response =
                    await _httpClient.SendAsync(request);

                var respuesta =
                    await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation(
                        "Solicitud de envío aceptada por WhatsApp para {Telefono}.",
                        telefono);

                    return new WhatsAppResultado
                    {
                        Exitoso = true,
                        Mensaje = "WhatsApp aceptó la solicitud de envío.",
                        RespuestaApi = respuesta
                    };
                }

                _logger.LogWarning(
                    "Error de WhatsApp API. Código HTTP: {Codigo}. Respuesta: {Respuesta}",
                    (int)response.StatusCode,
                    respuesta);

                return new WhatsAppResultado
                {
                    Exitoso = false,
                    Mensaje = $"WhatsApp API devolvió HTTP {(int)response.StatusCode}.",
                    RespuestaApi = respuesta
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al enviar el mensaje de WhatsApp.");

                return new WhatsAppResultado
                {
                    Exitoso = false,
                    Mensaje = "No se pudo conectar con WhatsApp.",
                    RespuestaApi = ex.Message
                };
            }
        }

        private static string NormalizarTelefono(string telefono)
        {
            return new string(telefono
                .Where(char.IsDigit)
                .ToArray());
        }

        private static WhatsAppResultado Error(string mensaje)
        {
            return new WhatsAppResultado
            {
                Exitoso = false,
                Mensaje = mensaje
            };
        }
    }

    public class WhatsAppResultado
    {
        public bool Exitoso { get; set; }

        public string Mensaje { get; set; } = string.Empty;

        public string? RespuestaApi { get; set; }
    }
}
