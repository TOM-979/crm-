using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models.Data;

namespace CRM7Canales.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(
            ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            // ============================
            // CONTACTOS
            // ============================

            ViewBag.Contactos =
                await _context.Contactos.CountAsync();

            ViewBag.ContactosActivos =
                await _context.Contactos
                    .CountAsync(x => x.Estado == "Activo");

            ViewBag.ContactosAutorizados =
                await _context.Contactos
                    .CountAsync(x => x.AceptaComunicaciones);


            // ============================
            // SEGMENTOS
            // ============================

            ViewBag.Segmentos =
                await _context.Segmentos.CountAsync();

            ViewBag.SegmentosActivos =
                await _context.Segmentos
                    .CountAsync(x => x.Activo);


            // ============================
            // CAMPAÑAS
            // ============================

            ViewBag.Campanas =
                await _context.Campanas.CountAsync();

            ViewBag.CampanasBorrador =
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Borrador");

            ViewBag.CampanasProgramadas =
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Programada");

            ViewBag.CampanasPreparadas =
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Preparada");

            ViewBag.CampanasEnviadas =
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Enviada");

            ViewBag.CampanasCanceladas =
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Cancelada");


            // ============================
            // MENSAJES
            // ============================

            ViewBag.Mensajes =
                await _context.MensajesEnviados.CountAsync();

            ViewBag.MensajesPendientes =
                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Pendiente");

            ViewBag.MensajesEnviados =
                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Enviado");

            ViewBag.MensajesError =
                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Error");


            // ============================
            // AUTOMATIZACIONES
            // ============================

            ViewBag.Automatizaciones =
                await _context.Automatizaciones.CountAsync();

            ViewBag.AutomatizacionesActivas =
                await _context.Automatizaciones
                    .CountAsync(x => x.Activa);


            // ============================
            // PLANTILLAS
            // ============================

            ViewBag.Plantillas =
                await _context.PlantillasMensajes.CountAsync();

            ViewBag.PlantillasActivas =
                await _context.PlantillasMensajes
                    .CountAsync(x => x.Estado == "Activa");


            // ============================
            // DATOS PARA GRÁFICO DE CAMPAÑAS
            // ============================

            ViewBag.CampanasChart = new[]
            {
                await _context.Campanas
                    .CountAsync(x => x.Estado == "Borrador"),

                await _context.Campanas
                    .CountAsync(x => x.Estado == "Programada"),

                await _context.Campanas
                    .CountAsync(x => x.Estado == "Preparada"),

                await _context.Campanas
                    .CountAsync(x => x.Estado == "Enviada"),

                await _context.Campanas
                    .CountAsync(x => x.Estado == "Cancelada")
            };


            // ============================
            // DATOS PARA GRÁFICO DE MENSAJES
            // ============================

            ViewBag.MensajesChart = new[]
            {
                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Pendiente"),

                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Enviado"),

                await _context.MensajesEnviados
                    .CountAsync(x => x.Estado == "Error")
            };


            // ============================
            // ACTIVIDAD RECIENTE
            // ============================

            ViewBag.UltimasCampanas =
                await _context.Campanas
                    .OrderByDescending(x => x.FechaCreacion)
                    .Take(5)
                    .ToListAsync();


            return View();
        }


        public IActionResult Privacy()
        {
            return View();
        }
    }
}