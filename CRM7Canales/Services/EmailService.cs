
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace CRM7Canales.Services
{
    public class EmailService
    {
        private readonly N8nService _n8nService;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            N8nService n8nService,
            ILogger<EmailService> logger)
        {
            _n8nService = n8nService;
            _logger = logger;
        }

        public async Task<EmailResultado> EnviarCorreoAsync(
            string destinatario,
            string asunto,
            string mensaje,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(destinatario))
            {
                return new EmailResultado
                {
                    Exitoso = false,
                    Mensaje = "El correo del destinatario es obligatorio."
                };
            }

            if (string.IsNullOrWhiteSpace(asunto))
            {
                return new EmailResultado
                {
                    Exitoso = false,
                    Mensaje = "El asunto del correo es obligatorio."
                };
            }

            if (string.IsNullOrWhiteSpace(mensaje))
            {
                return new EmailResultado
                {
                    Exitoso = false,
                    Mensaje = "El contenido del correo es obligatorio."
                };
            }

            try
            {
                var contacto = new ContactoCampanaEmailN8n
                {
                    Email = destinatario.Trim(),
                    Nombre = "",
                    Apellido = ""
                };

                await _n8nService.EnviarCampanaEmailAsync(
                    new List<ContactoCampanaEmailN8n>
                    {
                        contacto
                    },
                    asunto,
                    mensaje,
                    cancellationToken
                );

                _logger.LogInformation(
                    "Solicitud de correo enviada a n8n para {Destinatario}.",
                    destinatario);

                return new EmailResultado
                {
                    Exitoso = true,
                    Mensaje = "Solicitud recibida por n8n. Gmail procesará el envío.",
                    RespuestaApi = "Solicitud enviada a n8n."
                };
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning(
                    "Se canceló el envío del correo a {Destinatario}.",
                    destinatario);

                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error al enviar el correo mediante n8n a {Destinatario}.",
                    destinatario);

                return new EmailResultado
                {
                    Exitoso = false,
                    Mensaje = "No se pudo enviar la solicitud de correo a n8n.",
                    RespuestaApi = ex.Message
                };
            }
        }
    }

    public class EmailResultado
    {
        public bool Exitoso { get; set; }

        public string Mensaje { get; set; } = string.Empty;

        public string? RespuestaApi { get; set; }
    }
}
