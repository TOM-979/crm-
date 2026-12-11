
using CRM7Canales.Models;
using CRM7Canales.Models.Data;
using CRM7Canales.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static CRM7Canales.Services.N8nService;

namespace CRM7Canales.Controllers
{
    [Authorize]
    public class CampanasController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly N8nService _n8nService;

        public CampanasController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            N8nService n8nService)
        {
            _context = context;
            _environment = environment;
            _n8nService = n8nService;
        }

        // LISTADO
        public async Task<IActionResult> Index(
            string? buscar,
            string? estado,
            string? canal)
        {
            var campanas = _context.Campanas
                .Include(x => x.PlantillaMensaje)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                campanas = campanas.Where(x =>
                    x.Nombre.Contains(buscar) ||
                    x.Mensaje.Contains(buscar) ||
                    (x.Segmento != null &&
                     x.Segmento.Contains(buscar)));
            }

            if (!string.IsNullOrWhiteSpace(estado))
                campanas = campanas.Where(x => x.Estado == estado);

            if (!string.IsNullOrWhiteSpace(canal))
                campanas = campanas.Where(x => x.Canal == canal);

            ViewBag.Buscar = buscar;
            ViewBag.Estado = estado;
            ViewBag.Canal = canal;

            var resultado = await campanas
                .OrderByDescending(x => x.FechaCreacion)
                .ToListAsync();

            return View(resultado);
        }

        // CREAR
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await CargarDatos();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Nombre,Canal,Mensaje,Segmento,FechaProgramada,PlantillaMensajeId")]
            Campana campana,
            List<IFormFile>? archivos)
        {
            if (campana.PlantillaMensajeId.HasValue)
            {
                var plantilla = await _context.PlantillasMensajes
                    .FirstOrDefaultAsync(x =>
                        x.Id == campana.PlantillaMensajeId.Value);

                if (plantilla != null)
                {
                    campana.Mensaje = plantilla.Contenido;
                    campana.Canal = plantilla.Canal;
                }
            }

            if (string.IsNullOrWhiteSpace(campana.Mensaje))
            {
                ModelState.AddModelError(
                    "Mensaje",
                    "El mensaje de la campaña es obligatorio.");
            }

            if (campana.Canal != "WhatsApp" &&
                campana.Canal != "Email")
            {
                ModelState.AddModelError(
                    "Canal",
                    "Selecciona WhatsApp o Email.");
            }

            if (campana.FechaProgramada.HasValue &&
                campana.FechaProgramada.Value <= DateTime.Now)
            {
                ModelState.AddModelError(
                    "FechaProgramada",
                    "La fecha programada debe ser posterior a la fecha actual.");
            }

            string[] extensionesPermitidas =
            {
                ".jpg", ".jpeg", ".png", ".webp",
                ".pdf", ".doc", ".docx", ".xls", ".xlsx",
                ".mp4", ".mp3", ".ogg", ".amr"
            };

            var archivosValidos = archivos?
                .Where(a => a != null && a.Length > 0)
                .ToList() ?? new List<IFormFile>();

            if (archivosValidos.Count > 10)
            {
                ModelState.AddModelError(
                    "archivos",
                    "Puedes adjuntar como máximo 10 archivos.");
            }

            foreach (var archivo in archivosValidos)
            {
                string extension =
                    Path.GetExtension(archivo.FileName).ToLowerInvariant();

                if (!extensionesPermitidas.Contains(extension))
                {
                    ModelState.AddModelError(
                        "archivos",
                        $"El formato de {Path.GetFileName(archivo.FileName)} no está permitido.");
                }

                if (archivo.Length > 100 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        "archivos",
                        $"El archivo {Path.GetFileName(archivo.FileName)} supera los 100 MB.");
                }
            }

            if (!ModelState.IsValid)
            {
                await CargarDatos();
                return View(campana);
            }

            string carpeta = Path.Combine(
                _environment.WebRootPath ??
                Path.Combine(_environment.ContentRootPath, "wwwroot"),
                "uploads",
                "campanas");

            Directory.CreateDirectory(carpeta);

            var archivosGuardados = new List<string>();

            try
            {
                foreach (var archivo in archivosValidos)
                {
                    string extension =
                        Path.GetExtension(archivo.FileName).ToLowerInvariant();

                    string nombreGuardado =
                        Guid.NewGuid().ToString("N") + extension;

                    string rutaCompleta =
                        Path.Combine(carpeta, nombreGuardado);

                    using (var stream = new FileStream(
                        rutaCompleta, FileMode.CreateNew))
                    {
                        await archivo.CopyToAsync(stream);
                    }

                    archivosGuardados.Add(rutaCompleta);

                    campana.Adjuntos.Add(new CampanaAdjunto
                    {
                        ArchivoNombre = Path.GetFileName(archivo.FileName),
                        ArchivoRuta = "/uploads/campanas/" + nombreGuardado,
                        ArchivoTipo = archivo.ContentType,
                        TamanoBytes = archivo.Length,
                        FechaSubida = DateTime.Now
                    });
                }

                campana.FechaCreacion = DateTime.Now;

                campana.Estado = campana.FechaProgramada.HasValue
                    ? "Programada"
                    : "Borrador";

                _context.Campanas.Add(campana);
                await _context.SaveChangesAsync();

                TempData["Resultado"] =
                    $"Campaña creada correctamente. Archivos adjuntos: {archivosValidos.Count}.";

                return RedirectToAction(nameof(Index));
            }
            catch
            {
                foreach (string ruta in archivosGuardados)
                {
                    if (System.IO.File.Exists(ruta))
                        System.IO.File.Delete(ruta);
                }

                ModelState.AddModelError(
                    "",
                    "No se pudo guardar la campaña y sus archivos.");

                await CargarDatos();
                return View(campana);
            }
        }

        // PREPARAR MENSAJES
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ejecutar(int id)
        {
            var campana = await _context.Campanas
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            if (campana.Estado == "Enviada" ||
                campana.Estado == "En proceso")
            {
                TempData["Error"] =
                    "Esta campaña ya fue enviada o está en proceso.";

                return RedirectToAction(nameof(Index));
            }

            if (campana.Estado == "Cancelada")
            {
                TempData["Error"] =
                    "No se puede procesar una campaña cancelada.";

                return RedirectToAction(nameof(Index));
            }

            if (campana.Canal != "WhatsApp" &&
                campana.Canal != "Email")
            {
                TempData["Error"] = "Canal de campaña no válido.";
                return RedirectToAction(nameof(Index));
            }

            var contactosQuery = _context.Contactos
                .Where(x =>
                    x.Estado == "Activo" &&
                    x.AceptaComunicaciones);

            if (campana.Canal == "WhatsApp")
            {
                contactosQuery = contactosQuery.Where(x =>
                    x.Telefono != null &&
                    x.Telefono != "");
            }
            else
            {
                contactosQuery = contactosQuery.Where(x =>
                    x.Email != null &&
                    x.Email != "");
            }

            if (!string.IsNullOrWhiteSpace(campana.Segmento))
            {
                contactosQuery = contactosQuery.Where(x =>
                    x.Segmento == campana.Segmento);
            }

            var contactos = await contactosQuery.ToListAsync();

            if (!contactos.Any())
            {
                TempData["Error"] =
                    "No se encontraron contactos autorizados para esta campaña.";

                return RedirectToAction(nameof(Index));
            }

            int generados = 0;
            int existentes = 0;

            foreach (var contacto in contactos)
            {
                bool existe = await _context.MensajesEnviados
                    .AnyAsync(x =>
                        x.CampanaId == campana.Id &&
                        x.ContactoId == contacto.Id);

                if (existe)
                {
                    existentes++;
                    continue;
                }

                string mensaje = campana.Mensaje
                    .Replace("{{Nombre}}", contacto.Nombre ?? "")
                    .Replace("{{Apellido}}", contacto.Apellido ?? "");

                var nuevoMensaje = new MensajeEnviado
                {
                    ContactoId = contacto.Id,
                    CampanaId = campana.Id,
                    Canal = campana.Canal,
                    Mensaje = mensaje,
                    Estado = "Pendiente",
                    FechaEnvio = null
                };

                _context.MensajesEnviados.Add(nuevoMensaje);
                generados++;
            }

            campana.Estado = "Preparada";
            campana.FechaEnvio = null;
            campana.FechaProgramada = null;

            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                $"Campaña preparada correctamente. Mensajes generados: {generados}. Ya existentes: {existentes}.";

            return RedirectToAction(nameof(Index));
        }

        // ENVIAR CAMPAÑA POR WHATSAPP O EMAIL
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnviarMasiva(
            int id,
            CancellationToken cancellationToken)
        {
            var campana = await _context.Campanas
                .Include(x => x.Adjuntos)
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

            if (campana == null)
                return NotFound();

            if (campana.Estado != "Preparada")
            {
                TempData["Error"] =
                    "La campaña no está preparada para enviarse.";

                return RedirectToAction(nameof(Index));
            }

            if (campana.Canal != "WhatsApp" &&
                campana.Canal != "Email")
            {
                TempData["Error"] = "Canal de campaña no válido.";
                return RedirectToAction(nameof(Index));
            }

            var mensajes = await _context.MensajesEnviados
                .Include(x => x.Contacto)
                .Where(x =>
                    x.CampanaId == id &&
                    x.Estado == "Pendiente" &&
                    x.Contacto != null &&
                    x.Contacto.Estado == "Activo" &&
                    x.Contacto.AceptaComunicaciones)
                .ToListAsync(cancellationToken);

            // FILTRAR SEGÚN EL CANAL
            if (campana.Canal == "WhatsApp")
            {
                mensajes = mensajes
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x.Contacto!.Telefono))
                    .ToList();
            }
            else
            {
                mensajes = mensajes
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x.Contacto!.Email))
                    .ToList();
            }

            if (!mensajes.Any())
            {
                TempData["Error"] =
                    "No hay mensajes pendientes para contactos autorizados.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                // =============================================
                // ENVÍO POR WHATSAPP
                // =============================================
                if (campana.Canal == "WhatsApp")
                {
                    var listaParaN8n = mensajes.Select(m =>
                        new MensajeCampanaN8n
                        {
                            Telefono = m.Contacto!.Telefono!,
                            Nombre = m.Contacto.Nombre,
                            Apellido = m.Contacto.Apellido ?? "",
                            Mensaje = m.Mensaje
                        }).ToList();

                    string raizWeb = _environment.WebRootPath ??
                        Path.Combine(_environment.ContentRootPath, "wwwroot");

                    string carpetaPermitida = Path.GetFullPath(
                        Path.Combine(raizWeb, "uploads", "campanas"));

                    var archivosN8n = new List<ArchivoCampanaN8n>();

                    foreach (var adjunto in campana.Adjuntos)
                    {
                        string rutaRelativa = adjunto.ArchivoRuta
                            .TrimStart('/', '\\')
                            .Replace('/', Path.DirectorySeparatorChar)
                            .Replace('\\', Path.DirectorySeparatorChar);

                        string rutaCompleta = Path.GetFullPath(
                            Path.Combine(raizWeb, rutaRelativa));

                        string prefijoPermitido =
                            carpetaPermitida + Path.DirectorySeparatorChar;

                        if (!rutaCompleta.StartsWith(
                            prefijoPermitido,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "La ruta de uno de los archivos adjuntos no es válida.");
                        }

                        if (!System.IO.File.Exists(rutaCompleta))
                        {
                            throw new FileNotFoundException(
                                $"No se encontró el archivo {adjunto.ArchivoNombre}.");
                        }

                        byte[] bytes = await System.IO.File.ReadAllBytesAsync(
                            rutaCompleta, cancellationToken);

                        archivosN8n.Add(new ArchivoCampanaN8n
                        {
                            Nombre = adjunto.ArchivoNombre,
                            Tipo = string.IsNullOrWhiteSpace(adjunto.ArchivoTipo)
                                ? "application/octet-stream"
                                : adjunto.ArchivoTipo,
                            Extension = Path.GetExtension(adjunto.ArchivoNombre)
                                .ToLowerInvariant(),
                            TamanoBytes = bytes.Length,
                            ContenidoBase64 = Convert.ToBase64String(bytes)
                        });
                    }

                    // Compatibilidad con campañas antiguas de un solo archivo.
                    if (archivosN8n.Count == 0 &&
                        !string.IsNullOrWhiteSpace(campana.ArchivoRuta))
                    {
                        string rutaRelativa = campana.ArchivoRuta
                            .TrimStart('/', '\\')
                            .Replace('/', Path.DirectorySeparatorChar)
                            .Replace('\\', Path.DirectorySeparatorChar);

                        string rutaCompleta = Path.GetFullPath(
                            Path.Combine(raizWeb, rutaRelativa));

                        string prefijoPermitido =
                            carpetaPermitida + Path.DirectorySeparatorChar;

                        if (!rutaCompleta.StartsWith(
                            prefijoPermitido,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "La ruta del archivo adjunto no es válida.");
                        }

                        if (!System.IO.File.Exists(rutaCompleta))
                        {
                            throw new FileNotFoundException(
                                "No se encontró el archivo adjunto de la campaña.");
                        }

                        byte[] bytes = await System.IO.File.ReadAllBytesAsync(
                            rutaCompleta, cancellationToken);

                        archivosN8n.Add(new ArchivoCampanaN8n
                        {
                            Nombre = campana.ArchivoNombre ?? "archivo",
                            Tipo = campana.ArchivoTipo ??
                                "application/octet-stream",
                            Extension = Path.GetExtension(
                                campana.ArchivoNombre ?? "").ToLowerInvariant(),
                            TamanoBytes = bytes.Length,
                            ContenidoBase64 = Convert.ToBase64String(bytes)
                        });
                    }

                    await _n8nService.EnviarCampanaWhatsAppAsync(
                        listaParaN8n,
                        archivosN8n,
                        cancellationToken);

                    foreach (var mensaje in mensajes)
                    {
                        mensaje.Respuesta =
                            "Solicitud recibida por n8n. Pendiente de confirmación de WhatsApp.";
                    }

                    campana.Estado = "En proceso";

                    await _context.SaveChangesAsync(cancellationToken);

                    TempData["Resultado"] =
                        $"Solicitud de WhatsApp enviada a n8n para {mensajes.Count} contactos y {archivosN8n.Count} archivos. La entrega debe confirmarse mediante WhatsApp.";
                }

                // =============================================
                // ENVÍO POR EMAIL
                // =============================================

                else if (campana.Canal == "Email")
                {
                    int enviadosAN8n = 0;

                    string raizWeb = _environment.WebRootPath ??
                        Path.Combine(_environment.ContentRootPath, "wwwroot");

                    string carpetaPermitida = Path.GetFullPath(
                        Path.Combine(raizWeb, "uploads", "campanas"));

                    var archivosN8n = new List<ArchivoCampanaN8n>();

                    // Leer los archivos adjuntos guardados en la campaña.
                    foreach (var adjunto in campana.Adjuntos)
                    {
                        string rutaRelativa = adjunto.ArchivoRuta
                            .TrimStart('/', '\\')
                            .Replace('/', Path.DirectorySeparatorChar)
                            .Replace('\\', Path.DirectorySeparatorChar);

                        string rutaCompleta = Path.GetFullPath(
                            Path.Combine(raizWeb, rutaRelativa));

                        string prefijoPermitido =
                            carpetaPermitida + Path.DirectorySeparatorChar;

                        if (!rutaCompleta.StartsWith(
                            prefijoPermitido,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "La ruta de uno de los archivos adjuntos no es válida.");
                        }

                        if (!System.IO.File.Exists(rutaCompleta))
                        {
                            throw new FileNotFoundException(
                                $"No se encontró el archivo {adjunto.ArchivoNombre}.");
                        }

                        byte[] bytes = await System.IO.File.ReadAllBytesAsync(
                            rutaCompleta, cancellationToken);

                        archivosN8n.Add(new ArchivoCampanaN8n
                        {
                            Nombre = Path.GetFileName(adjunto.ArchivoNombre),
                            Tipo = string.IsNullOrWhiteSpace(adjunto.ArchivoTipo)
                                ? "application/octet-stream"
                                : adjunto.ArchivoTipo,
                            Extension = Path.GetExtension(adjunto.ArchivoNombre)
                                .ToLowerInvariant(),
                            TamanoBytes = bytes.Length,
                            ContenidoBase64 = Convert.ToBase64String(bytes)
                        });
                    }

                    // Enviar cada correo personalizado con los mismos adjuntos.
                    foreach (var mensaje in mensajes)
                    {
                        var contactoEmail = new ContactoCampanaEmailN8n
                        {
                            Email = mensaje.Contacto!.Email!,
                            Nombre = mensaje.Contacto.Nombre ?? "",
                            Apellido = mensaje.Contacto.Apellido ?? ""
                        };

                        await _n8nService.EnviarCampanaEmailAsync(
                            new List<ContactoCampanaEmailN8n>
                            {
                contactoEmail
                            },
                            campana.Nombre,
                            mensaje.Mensaje,
                            cancellationToken,
                            archivosN8n
                        );

                        mensaje.Respuesta =
                            "Solicitud recibida por n8n. Pendiente de confirmación de Gmail.";

                        enviadosAN8n++;
                    }

                    campana.Estado = "En proceso";

                    await _context.SaveChangesAsync(cancellationToken);

                    TempData["Resultado"] =
                        $"Solicitudes de Email enviadas a n8n para {enviadosAN8n} contactos y {archivosN8n.Count} archivos.";
                }

            }
            catch (Exception ex)
            {
                TempData["Error"] =
                    "No se pudo enviar la campaña a n8n: " + ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        // CANCELAR
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int id)
        {
            var campana = await _context.Campanas
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            if (campana.Estado == "Enviada" ||
                campana.Estado == "En proceso")
            {
                TempData["Error"] =
                    "No se puede cancelar una campaña enviada o en proceso.";

                return RedirectToAction(nameof(Index));
            }

            campana.Estado = "Cancelada";
            campana.FechaProgramada = null;

            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                "Campaña cancelada correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // EDITAR
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var campana = await _context.Campanas
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            if (campana.Estado == "Enviada" ||
                campana.Estado == "En proceso")
            {
                TempData["Error"] =
                    "Una campaña enviada o en proceso no puede editarse.";

                return RedirectToAction(nameof(Index));
            }

            await CargarDatos();
            return View(campana);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Nombre,Canal,Mensaje,Segmento,Estado,FechaCreacion,FechaProgramada,FechaEnvio,PlantillaMensajeId")]
            Campana campana)
        {
            if (id != campana.Id)
                return NotFound();

            if (campana.PlantillaMensajeId.HasValue)
            {
                var plantilla = await _context.PlantillasMensajes
                    .FirstOrDefaultAsync(x =>
                        x.Id == campana.PlantillaMensajeId.Value);

                if (plantilla != null)
                {
                    campana.Mensaje = plantilla.Contenido;
                    campana.Canal = plantilla.Canal;
                }
            }

            if (campana.FechaProgramada.HasValue &&
                campana.FechaProgramada.Value <= DateTime.Now)
            {
                ModelState.AddModelError(
                    "FechaProgramada",
                    "La fecha programada debe ser posterior a la fecha actual.");
            }

            if (ModelState.IsValid)
            {
                var existente = await _context.Campanas
                    .FirstOrDefaultAsync(x => x.Id == id);

                if (existente == null)
                    return NotFound();

                existente.Nombre = campana.Nombre;
                existente.Canal = campana.Canal;
                existente.Mensaje = campana.Mensaje;
                existente.Segmento = campana.Segmento;
                existente.PlantillaMensajeId =
                    campana.PlantillaMensajeId;

                existente.FechaProgramada = campana.FechaProgramada;

                if (existente.Estado != "Cancelada" &&
                    existente.Estado != "Enviada" &&
                    existente.Estado != "En proceso")
                {
                    existente.Estado =
                        campana.FechaProgramada.HasValue
                            ? "Programada"
                            : "Borrador";
                }

                await _context.SaveChangesAsync();

                TempData["Resultado"] =
                    "Campaña actualizada correctamente.";

                return RedirectToAction(nameof(Index));
            }

            await CargarDatos();
            return View(campana);
        }

        // DETALLES
        public async Task<IActionResult> Details(int id)
        {
            var campana = await _context.Campanas
                .Include(x => x.PlantillaMensaje)
                .Include(x => x.Adjuntos)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            return View(campana);
        }

        // ELIMINAR
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var campana = await _context.Campanas
                .Include(x => x.PlantillaMensaje)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            return View(campana);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var campana = await _context.Campanas
                .FirstOrDefaultAsync(x => x.Id == id);

            if (campana == null)
                return NotFound();

            bool tieneMensajes = await _context.MensajesEnviados
                .AnyAsync(x => x.CampanaId == id);

            if (tieneMensajes)
            {
                TempData["Error"] =
                    "No se puede eliminar la campaña porque tiene mensajes asociados.";

                return RedirectToAction(nameof(Index));
            }

            _context.Campanas.Remove(campana);
            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                "Campaña eliminada correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // CARGAR PLANTILLAS Y SEGMENTOS
        private async Task CargarDatos()
        {
            ViewBag.Plantillas = await _context.PlantillasMensajes
                .Where(x => x.Estado == "Activa")
                .OrderBy(x => x.Nombre)
                .ToListAsync();

            ViewBag.Segmentos = await _context.Segmentos
                .Where(x => x.Activo)
                .OrderBy(x => x.Nombre)
                .ToListAsync();
        }
    }
}
