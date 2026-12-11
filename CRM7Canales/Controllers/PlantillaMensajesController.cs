using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models;
using CRM7Canales.Models.Data;

namespace CRM7Canales.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class PlantillaMensajesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PlantillaMensajesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: PlantillaMensajes
        public async Task<IActionResult> Index()
        {
            return View(await _context.PlantillasMensajes.ToListAsync());
        }

        // GET: PlantillaMensajes/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var plantillaMensaje = await _context.PlantillasMensajes
                .FirstOrDefaultAsync(m => m.Id == id);
            if (plantillaMensaje == null)
            {
                return NotFound();
            }

            return View(plantillaMensaje);
        }

        // GET: PlantillaMensajes/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: PlantillaMensajes/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Nombre,Contenido,Canal,Estado,FechaCreacion")] PlantillaMensaje plantillaMensaje)
        {
            if (ModelState.IsValid)
            {
                _context.Add(plantillaMensaje);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(plantillaMensaje);
        }

        // GET: PlantillaMensajes/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var plantillaMensaje = await _context.PlantillasMensajes.FindAsync(id);
            if (plantillaMensaje == null)
            {
                return NotFound();
            }
            return View(plantillaMensaje);
        }

        // POST: PlantillaMensajes/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Nombre,Contenido,Canal,Estado,FechaCreacion")] PlantillaMensaje plantillaMensaje)
        {
            if (id != plantillaMensaje.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(plantillaMensaje);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!PlantillaMensajeExists(plantillaMensaje.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(plantillaMensaje);
        }

        // GET: PlantillaMensajes/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var plantillaMensaje = await _context.PlantillasMensajes
                .FirstOrDefaultAsync(m => m.Id == id);
            if (plantillaMensaje == null)
            {
                return NotFound();
            }

            return View(plantillaMensaje);
        }

        // POST: PlantillaMensajes/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var plantillaMensaje = await _context.PlantillasMensajes.FindAsync(id);
            if (plantillaMensaje != null)
            {
                _context.PlantillasMensajes.Remove(plantillaMensaje);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool PlantillaMensajeExists(int id)
        {
            return _context.PlantillasMensajes.Any(e => e.Id == id);
        }
    }
}
