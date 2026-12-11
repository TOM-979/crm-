
using CRM7Canales.Models.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM7Canales.Services
{
    public class CampanaProgramadaService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CampanaProgramadaService> _logger;

        public CampanaProgramadaService(
            IServiceScopeFactory scopeFactory,
            ILogger<CampanaProgramadaService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(
            CancellationToken stoppingToken)
        {
            _logger.LogInformation(
                "Servicio de campañas programadas iniciado.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcesarCampanasAsync(stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error al procesar campañas programadas.");
                }

                try
                {
                    await Task.Delay(
                        TimeSpan.FromMinutes(1),
                        stoppingToken);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }

            _logger.LogInformation(
                "Servicio de campañas programadas detenido.");
        }

        private async Task ProcesarCampanasAsync(
            CancellationToken cancellationToken)
        {
            await using var scope =
                _scopeFactory.CreateAsyncScope();

            var context =
                scope.ServiceProvider
                    .GetRequiredService<ApplicationDbContext>();

            var ahora = DateTime.Now;

            var campanas = await context.Campanas
                .Where(x =>
                    x.Estado == "Programada" &&
                    x.FechaProgramada.HasValue &&
                    x.FechaProgramada.Value <= ahora)
                .ToListAsync(cancellationToken);

            if (!campanas.Any())
                return;

            foreach (var campana in campanas)
            {
                try
                {
                    if (campana.Canal != "Email" &&
                        campana.Canal != "WhatsApp")
                    {
                        _logger.LogWarning(
                            "La campaña {CampanaId} tiene un canal no válido.",
                            campana.Id);

                        continue;
                    }

                    var contactosQuery = context.Contactos
                        .Where(x =>
                            x.AceptaComunicaciones &&
                            x.Estado == "Activo");

                    if (campana.Canal == "Email")
                    {
                        contactosQuery = contactosQuery.Where(x =>
                            x.Email != null &&
                            x.Email != "");
                    }
                    else
                    {
                        contactosQuery = contactosQuery.Where(x =>
                            x.Telefono != null &&
                            x.Telefono != "");
                    }

                    if (!string.IsNullOrWhiteSpace(campana.Segmento))
                    {
                        contactosQuery = contactosQuery.Where(x =>
                            x.Segmento == campana.Segmento);
                    }

                    var contactos = await contactosQuery
                        .ToListAsync(cancellationToken);

                    int generados = 0;

                    foreach (var contacto in contactos)
                    {
                        bool existe = await context.MensajesEnviados
                            .AnyAsync(x =>
                                x.CampanaId == campana.Id &&
                                x.ContactoId == contacto.Id,
                                cancellationToken);

                        if (existe)
                            continue;

                        string mensaje = campana.Mensaje
                            .Replace(
                                "{{Nombre}}",
                                contacto.Nombre ?? "")
                            .Replace(
                                "{{Apellido}}",
                                contacto.Apellido ?? "");

                        context.MensajesEnviados.Add(
                            new Models.MensajeEnviado
                            {
                                ContactoId = contacto.Id,
                                CampanaId = campana.Id,
                                Canal = campana.Canal,
                                Mensaje = mensaje,
                                Estado = "Pendiente",
                                FechaEnvio = null
                            });

                        generados++;
                    }

                    campana.Estado = "Preparada";

                    // Todavía no se ha realizado el envío.
                    campana.FechaEnvio = null;

                    await context.SaveChangesAsync(
                        cancellationToken);

                    _logger.LogInformation(
                        "Campaña {CampanaId} preparada. " +
                        "{Cantidad} mensajes generados.",
                        campana.Id,
                        generados);
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Error procesando campaña {CampanaId}.",
                        campana.Id);
                }
            }
        }
    }
}
