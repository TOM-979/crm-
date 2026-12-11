
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models.Data;
using CRM7Canales.Services;

namespace CRM7Canales.Controllers
{
    [Authorize]
    public class MensajeEnviadosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly WhatsAppService _whatsappService;
        private readonly N8nService _n8nService;

        public MensajeEnviadosController(
            ApplicationDbContext context,
            WhatsAppService whatsappService,
            N8nService n8nService)
        {
            _context = context;
            _whatsappService = whatsappService;
            _n8nService = n8nService;
        }

        // =====================================================
        // LISTADO DE MENSAJES
        // =====================================================

        public async Task<IActionResult> Index(
            string? buscar,
            string? estado,
            string? canal)
        {
            var mensajes = _context.MensajesEnviados
                .Include(x => x.Contacto)
                .Include(x => x.Campana)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                mensajes = mensajes.Where(x =>
                    x.Mensaje.Contains(buscar) ||
                    (x.Contacto != null &&
                        (
                            x.Contacto.Nombre.Contains(buscar) ||
                            (x.Contacto.Apellido != null &&
                             x.Contacto.Apellido.Contains(buscar)) ||
                            (x.Contacto.Telefono != null &&
                             x.Contacto.Telefono.Contains(buscar)) ||
                            (x.Contacto.Email != null &&
                             x.Contacto.Email.Contains(buscar))
                        )) ||
                    (x.Campana != null &&
                     x.Campana.Nombre.Contains(buscar)));
            }

            if (!string.IsNullOrWhiteSpace(estado))
                mensajes = mensajes.Where(x => x.Estado == estado);

            if (!string.IsNullOrWhiteSpace(canal))
                mensajes = mensajes.Where(x => x.Canal == canal);

            ViewBag.Buscar = buscar;
            ViewBag.Estado = estado;
            ViewBag.Canal = canal;

            var resultado = await mensajes
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return View(resultado);
        }

        // =====================================================
        // ENVÍO INDIVIDUAL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Enviar(int id)
        {
            var mensaje = await _context.MensajesEnviados
                .Include(x => x.Contacto)
                .Include(x => x.Campana)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (mensaje == null)
                return NotFound();

            if (mensaje.Estado == "Enviado")
            {
                TempData["Error"] =
                    "Este mensaje ya fue enviado.";

                return RedirectToAction(nameof(Index));
            }

            if (mensaje.Contacto == null)
            {
                mensaje.Estado = "Error";
                mensaje.Respuesta = "No se encontró el contacto.";

                await _context.SaveChangesAsync();

                TempData["Error"] = mensaje.Respuesta;
                return RedirectToAction(nameof(Index));
            }

            try
            {
                // WHATSAPP
                if (mensaje.Canal == "WhatsApp")
                {
                    if (string.IsNullOrWhiteSpace(
                        mensaje.Contacto.Telefono))
                    {
                        mensaje.Estado = "Error";
                        mensaje.Respuesta =
                            "El contacto no tiene teléfono.";

                        await _context.SaveChangesAsync();

                        TempData["Error"] = mensaje.Respuesta;
                        return RedirectToAction(nameof(Index));
                    }

                    var resultado = await _whatsappService
                        .EnviarMensajeAsync(
                            mensaje.Contacto.Telefono,
                            mensaje.Mensaje);

                    if (resultado.Exitoso)
                    {
                        mensaje.Estado = "Enviado";
                        mensaje.FechaEnvio = DateTime.Now;
                        mensaje.Respuesta = resultado.RespuestaApi;

                        TempData["Resultado"] =
                            $"WhatsApp aceptado por la API para {mensaje.Contacto.Nombre}.";
                    }
                    else
                    {
                        mensaje.Estado = "Error";
                        mensaje.Respuesta =
                            $"{resultado.Mensaje} {resultado.RespuestaApi}";

                        TempData["Error"] =
                            $"No se pudo enviar el WhatsApp a {mensaje.Contacto.Nombre}.";
                    }
                }

                // CORREO ELECTRÓNICO MEDIANTE N8N + GMAIL
                else if (mensaje.Canal == "Email")
                {
                    if (string.IsNullOrWhiteSpace(
                        mensaje.Contacto.Email))
                    {
                        mensaje.Estado = "Error";
                        mensaje.Respuesta =
                            "El contacto no tiene correo electrónico.";

                        await _context.SaveChangesAsync();

                        TempData["Error"] = mensaje.Respuesta;
                        return RedirectToAction(nameof(Index));
                    }

                    var asunto = !string.IsNullOrWhiteSpace(
                        mensaje.Campana?.Nombre)
                        ? mensaje.Campana.Nombre
                        : "Mensaje de CRM7Canales";

                    await _n8nService.EnviarCampanaEmailAsync(
                        new List<ContactoCampanaEmailN8n>
                        {
                            new ContactoCampanaEmailN8n
                            {
                                Email = mensaje.Contacto.Email,
                                Nombre = mensaje.Contacto.Nombre,
                                Apellido = mensaje.Contacto.Apellido ?? ""
                            }
                        },
                        asunto,
                        mensaje.Mensaje);

                    mensaje.Estado = "Enviado";
                    mensaje.FechaEnvio = DateTime.Now;
                    mensaje.Respuesta =
                        "Solicitud aceptada por n8n. Revisar ejecución de Gmail.";

                    TempData["Resultado"] =
                        $"Solicitud de correo enviada a n8n para {mensaje.Contacto.Email}.";
                }
                else
                {
                    mensaje.Estado = "Error";
                    mensaje.Respuesta =
                        "Canal de comunicación no soportado.";

                    TempData["Error"] = mensaje.Respuesta;
                }
            }
            catch (Exception ex)
            {
                mensaje.Estado = "Error";
                mensaje.Respuesta =
                    $"Error durante el envío: {ex.Message}";

                TempData["Error"] =
                    "No se pudo procesar el envío. Revisa la respuesta del servicio.";
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // ENVÍO MASIVO DE UNA CAMPAÑA
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnviarCampana(int campanaId)
        {
            var mensajes = await _context.MensajesEnviados
                .Include(x => x.Contacto)
                .Include(x => x.Campana)
                .Where(x =>
                    x.CampanaId == campanaId &&
                    x.Estado == "Pendiente" &&
                    (x.Canal == "WhatsApp" || x.Canal == "Email"))
                .OrderBy(x => x.Id)
                .ToListAsync();

            if (!mensajes.Any())
            {
                TempData["Error"] =
                    "No existen mensajes pendientes para esta campaña.";

                return RedirectToAction(nameof(Index));
            }

            int enviados = 0;
            int errores = 0;

            foreach (var mensaje in mensajes)
            {
                try
                {
                    if (mensaje.Contacto == null)
                    {
                        mensaje.Estado = "Error";
                        mensaje.Respuesta =
                            "No se encontró el contacto.";

                        errores++;
                        await _context.SaveChangesAsync();
                        continue;
                    }

                    // WHATSAPP
                    if (mensaje.Canal == "WhatsApp")
                    {
                        if (string.IsNullOrWhiteSpace(
                            mensaje.Contacto.Telefono))
                        {
                            mensaje.Estado = "Error";
                            mensaje.Respuesta =
                                "El contacto no tiene teléfono.";

                            errores++;
                        }
                        else
                        {
                            var resultado = await _whatsappService
                                .EnviarMensajeAsync(
                                    mensaje.Contacto.Telefono,
                                    mensaje.Mensaje);

                            if (resultado.Exitoso)
                            {
                                mensaje.Estado = "Enviado";
                                mensaje.FechaEnvio = DateTime.Now;
                                mensaje.Respuesta =
                                    resultado.RespuestaApi;

                                enviados++;
                            }
                            else
                            {
                                mensaje.Estado = "Error";
                                mensaje.Respuesta =
                                    $"{resultado.Mensaje} {resultado.RespuestaApi}";

                                errores++;
                            }
                        }
                    }

                    // EMAIL MEDIANTE N8N + GMAIL
                    else if (mensaje.Canal == "Email")
                    {
                        if (string.IsNullOrWhiteSpace(
                            mensaje.Contacto.Email))
                        {
                            mensaje.Estado = "Error";
                            mensaje.Respuesta =
                                "El contacto no tiene correo electrónico.";

                            errores++;
                        }
                        else
                        {
                            var asunto = !string.IsNullOrWhiteSpace(
                                mensaje.Campana?.Nombre)
                                ? mensaje.Campana.Nombre
                                : "Mensaje de CRM7Canales";

                            await _n8nService.EnviarCampanaEmailAsync(
                                new List<ContactoCampanaEmailN8n>
                                {
                                    new ContactoCampanaEmailN8n
                                    {
                                        Email = mensaje.Contacto.Email,
                                        Nombre = mensaje.Contacto.Nombre,
                                        Apellido = mensaje.Contacto.Apellido ?? ""
                                    }
                                },
                                asunto,
                                mensaje.Mensaje);

                            mensaje.Estado = "Enviado";
                            mensaje.FechaEnvio = DateTime.Now;
                            mensaje.Respuesta =
                                "Solicitud aceptada por n8n. Revisar ejecución de Gmail.";

                            enviados++;
                        }
                    }

                    await _context.SaveChangesAsync();

                    // Pausa breve entre solicitudes
                    await Task.Delay(300);
                }
                catch (Exception ex)
                {
                    mensaje.Estado = "Error";
                    mensaje.Respuesta =
                        $"Error durante el envío: {ex.Message}";

                    errores++;

                    await _context.SaveChangesAsync();
                }
            }

            var campana = await _context.Campanas
                .FirstOrDefaultAsync(x => x.Id == campanaId);

            if (campana != null)
            {
                campana.Estado = errores == 0
                    ? "Enviada"
                    : "Preparada";

                campana.FechaEnvio = DateTime.Now;

                await _context.SaveChangesAsync();
            }

            TempData["Resultado"] =
                $"Proceso finalizado. Solicitudes aceptadas: {enviados}. Errores: {errores}.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // REINTENTAR UN MENSAJE
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reintentar(int id)
        {
            var mensaje = await _context.MensajesEnviados
                .FindAsync(id);

            if (mensaje == null)
                return NotFound();

            mensaje.Estado = "Pendiente";
            mensaje.Respuesta = null;
            mensaje.FechaEnvio = null;

            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                "Mensaje preparado nuevamente para envío.";

            return RedirectToAction(nameof(Index));
        }
    }
}
