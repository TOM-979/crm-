using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models.Data;

namespace CRM7Canales.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class ReportesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ReportesController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.TotalContactos = await _context.Contactos.CountAsync();

            ViewBag.ContactosActivos = await _context.Contactos
                .CountAsync(x => x.Estado == "Activo");

            ViewBag.ContactosAutorizados = await _context.Contactos
                .CountAsync(x => x.AceptaComunicaciones);

            ViewBag.TotalCampanas = await _context.Campanas.CountAsync();

            ViewBag.CampanasPreparadas = await _context.Campanas
                .CountAsync(x => x.Estado == "Preparada");

            ViewBag.TotalMensajes = await _context.MensajesEnviados.CountAsync();

            ViewBag.MensajesEnviados = await _context.MensajesEnviados
                .CountAsync(x => x.Estado == "Enviado");

            ViewBag.MensajesPendientes = await _context.MensajesEnviados
                .CountAsync(x => x.Estado == "Pendiente");

            ViewBag.MensajesError = await _context.MensajesEnviados
                .CountAsync(x => x.Estado == "Error");

            ViewBag.TotalAutomatizaciones =
                await _context.Automatizaciones.CountAsync();

            ViewBag.AutomatizacionesActivas =
                await _context.Automatizaciones.CountAsync(x => x.Activa);

            ViewBag.TotalPlantillas =
                await _context.PlantillasMensajes.CountAsync();

            return View();
        }
    }
}