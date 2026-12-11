using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models;
using CRM7Canales.Models.Data;

namespace CRM7Canales.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class AutomatizacionesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AutomatizacionesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // LISTAR AUTOMATIZACIONES
        public async Task<IActionResult> Index()
        {
            var automatizaciones = await _context.Automatizaciones
                .OrderByDescending(x => x.FechaCreacion)
                .ToListAsync();

            return View(automatizaciones);
        }

        // CREAR
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Id,Nombre,Disparador,Accion,Condicion,Mensaje,Canal,Activa,FechaCreacion")]
            Automatizacion automatizacion)
        {
            if (ModelState.IsValid)
            {
                automatizacion.FechaCreacion = DateTime.Now;

                _context.Automatizaciones.Add(automatizacion);

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(automatizacion);
        }

        // ACTIVAR / DESACTIVAR
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var automatizacion = await _context.Automatizaciones
                .FindAsync(id);

            if (automatizacion == null)
                return NotFound();

            automatizacion.Activa = !automatizacion.Activa;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // ELIMINAR
        public async Task<IActionResult> Delete(int id)
        {
            var automatizacion = await _context.Automatizaciones
                .FindAsync(id);

            if (automatizacion == null)
                return NotFound();

            _context.Automatizaciones.Remove(automatizacion);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}