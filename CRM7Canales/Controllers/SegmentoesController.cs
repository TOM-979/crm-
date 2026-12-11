using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models;
using CRM7Canales.Models.Data;

namespace CRM7Canales.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class SegmentoesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SegmentoesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // LISTAR SEGMENTOS
        public async Task<IActionResult> Index(string? buscar)
        {
            var segmentos = _context.Segmentos.AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                segmentos = segmentos.Where(x =>
                    x.Nombre.Contains(buscar) ||
                    (x.Descripcion != null &&
                     x.Descripcion.Contains(buscar)));
            }

            ViewBag.Buscar = buscar;

            return View(await segmentos
                .OrderByDescending(x => x.Id)
                .ToListAsync());
        }

        // CREAR
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Id,Nombre,Descripcion,Activo,FechaCreacion")]
            Segmento segmento)
        {
            if (ModelState.IsValid)
            {
                segmento.Activo = true;
                segmento.FechaCreacion = DateTime.Now;

                _context.Segmentos.Add(segmento);

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(segmento);
        }

        // EDITAR
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var segmento = await _context.Segmentos.FindAsync(id);

            if (segmento == null)
                return NotFound();

            return View(segmento);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Nombre,Descripcion,Activo,FechaCreacion")]
            Segmento segmento)
        {
            if (id != segmento.Id)
                return NotFound();

            if (ModelState.IsValid)
            {
                _context.Update(segmento);

                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            return View(segmento);
        }

        // ACTIVAR / DESACTIVAR
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var segmento = await _context.Segmentos.FindAsync(id);

            if (segmento == null)
                return NotFound();

            segmento.Activo = !segmento.Activo;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // ELIMINAR
        public async Task<IActionResult> Delete(int id)
        {
            var segmento = await _context.Segmentos.FindAsync(id);

            if (segmento == null)
                return NotFound();

            _context.Segmentos.Remove(segmento);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}