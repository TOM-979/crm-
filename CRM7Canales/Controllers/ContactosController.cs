using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CRM7Canales.Services;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CRM7Canales.Models;
using CRM7Canales.Models.Data;
using ClosedXML.Excel;

namespace CRM7Canales.Controllers
{
    [Authorize]
    public class ContactosController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly WhatsAppService _whatsAppService;

        public ContactosController(
            ApplicationDbContext context,
            WhatsAppService whatsAppService)
        {
            _context = context;
            _whatsAppService = whatsAppService;
        }

        // =====================================================
        // LISTADO Y FILTROS
        // =====================================================

        public async Task<IActionResult> Index(
            string? buscar,
            string? estado,
            string? segmento,
            string? comunicacion,
            string? tipo)
        {
            var contactos = _context.Contactos.AsQueryable();

            if (!string.IsNullOrWhiteSpace(buscar))
            {
                contactos = contactos.Where(x =>
                    x.Nombre.Contains(buscar) ||
                    (x.Apellido != null && x.Apellido.Contains(buscar)) ||
                    (x.Telefono != null && x.Telefono.Contains(buscar)) ||
                    (x.Email != null && x.Email.Contains(buscar)) ||
                    (x.Empresa != null && x.Empresa.Contains(buscar)));
            }

            if (!string.IsNullOrWhiteSpace(estado))
            {
                contactos = contactos.Where(x => x.Estado == estado);
            }

            if (!string.IsNullOrWhiteSpace(segmento))
            {
                contactos = contactos.Where(x => x.Segmento == segmento);
            }

            if (comunicacion == "Autorizado")
            {
                contactos = contactos.Where(x => x.AceptaComunicaciones);
            }
            else if (comunicacion == "NoAutorizado")
            {
                contactos = contactos.Where(x => !x.AceptaComunicaciones);
            }

            if (!string.IsNullOrWhiteSpace(tipo))
            {
                contactos = contactos.Where(x => x.Tipo == tipo);
            }

            ViewBag.Buscar = buscar;
            ViewBag.Estado = estado;
            ViewBag.Segmento = segmento;
            ViewBag.Comunicacion = comunicacion;

            ViewBag.Segmentos = await _context.Segmentos
                .Where(x => x.Activo)
                .OrderBy(x => x.Nombre)
                .ToListAsync();

            var resultado = await contactos
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return View(resultado);
        }

        // =====================================================
        // DETALLES
        // =====================================================

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var contacto = await _context.Contactos
                .FirstOrDefaultAsync(x => x.Id == id);

            if (contacto == null)
                return NotFound();

            ViewBag.Cotizaciones = await _context.CotizacionesRecibidas
                .Where(x => x.ContactoId == contacto.Id)
                .OrderByDescending(x => x.Fecha)
                .ToListAsync();

            return View(contacto);
        }

        // =====================================================
        // CREAR
        // =====================================================

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Id,Nombre,Apellido,Telefono,Email,Empresa,Segmento,Estado,AceptaComunicaciones,FechaRegistro")]
            Contacto contacto)
        {
            if (ModelState.IsValid)
            {
                contacto.Estado = "Activo";
                contacto.FechaRegistro = DateTime.Now;

                _context.Contactos.Add(contacto);
                await _context.SaveChangesAsync();

                TempData["Resultado"] =
                    "Contacto registrado correctamente.";

                // Automatización para nuevos contactos.
                await EjecutarAutomatizacionesAsync(
                    contacto, "Nuevo contacto");

                // Automatización para contactos que ingresan
                // directamente a un segmento.
                if (!string.IsNullOrWhiteSpace(contacto.Segmento))
                {
                    await EjecutarAutomatizacionesAsync(
                        contacto, "Contacto entra en segmento");
                }

                return RedirectToAction(nameof(Index));
            }

            return View(contacto);
        }

        // =====================================================
        // EDITAR
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var contacto = await _context.Contactos.FindAsync(id);

            if (contacto == null)
                return NotFound();

            return View(contacto);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Nombre,Apellido,Telefono,Email,Empresa,Segmento,Estado,AceptaComunicaciones,FechaRegistro")]
            Contacto contacto)
        {
            if (id != contacto.Id)
                return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    // Recuperar los datos anteriores.
                    var contactoAnterior = await _context.Contactos
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.Id == id);

                    if (contactoAnterior == null)
                        return NotFound();

                    // Comprobar si cambió el segmento.
                    bool cambioSegmento = !string.Equals(
                        contactoAnterior.Segmento?.Trim(),
                        contacto.Segmento?.Trim(),
                        StringComparison.OrdinalIgnoreCase);

                    // El formulario no incluye el tipo: se conserva.
                    contacto.Tipo = contactoAnterior.Tipo;

                    _context.Update(contacto);
                    await _context.SaveChangesAsync();

                    TempData["Resultado"] =
                        "Contacto actualizado correctamente.";

                    // Ejecutar automatización solamente
                    // cuando el contacto cambia de segmento.
                    if (cambioSegmento &&
                        !string.IsNullOrWhiteSpace(contacto.Segmento))
                    {
                        await EjecutarAutomatizacionesAsync(
                            contacto, "Contacto entra en segmento");
                    }
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ContactoExists(contacto.Id))
                        return NotFound();

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            return View(contacto);
        }

        // =====================================================
        // ELIMINAR
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var contacto = await _context.Contactos
                .FirstOrDefaultAsync(x => x.Id == id);

            if (contacto == null)
                return NotFound();

            return View(contacto);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var contacto = await _context.Contactos.FindAsync(id);

            if (contacto != null)
            {
                _context.Contactos.Remove(contacto);
                await _context.SaveChangesAsync();
            }

            TempData["Resultado"] =
                "Contacto eliminado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // CAMBIAR ESTADO
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id)
        {
            var contacto = await _context.Contactos.FindAsync(id);

            if (contacto == null)
                return NotFound();

            contacto.Estado = contacto.Estado == "Activo"
                ? "Inactivo"
                : "Activo";

            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                "Estado del contacto actualizado.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // MARCAR COMO CLIENTE
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarcarCliente(int id)
        {
            var contacto = await _context.Contactos.FindAsync(id);

            if (contacto == null)
                return NotFound();

            contacto.Tipo = "Cliente";

            await _context.SaveChangesAsync();

            TempData["Mensaje"] =
                "Contacto marcado como cliente.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // CAMBIAR AUTORIZACIÓN
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarComunicacion(int id)
        {
            var contacto = await _context.Contactos.FindAsync(id);

            if (contacto == null)
                return NotFound();

            contacto.AceptaComunicaciones =
                !contacto.AceptaComunicaciones;

            await _context.SaveChangesAsync();

            TempData["Resultado"] =
                "Autorización de comunicación actualizada.";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // IMPORTAR CONTACTOS: EXCEL Y CSV
        // =====================================================

        [HttpGet]
        public IActionResult Importar()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(10_000_000)]
        public async Task<IActionResult> Importar(IFormFile archivo)
        {
            if (archivo == null || archivo.Length == 0)
            {
                TempData["Error"] =
                    "Selecciona un archivo para importar.";

                return RedirectToAction(nameof(Importar));
            }

            if (archivo.Length > 10_000_000)
            {
                TempData["Error"] =
                    "El archivo no puede superar los 10 MB.";

                return RedirectToAction(nameof(Importar));
            }

            string extension = Path.GetExtension(archivo.FileName);

            if (!extension.Equals(".csv", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Formato no válido. Selecciona un archivo CSV o Excel (.xlsx).";

                return RedirectToAction(nameof(Importar));
            }

            int importados = 0;
            int duplicados = 0;
            int errores = 0;

            try
            {
                var filas = new List<string[]>();

                // -------------------------------------------------
                // LEER EXCEL
                // -------------------------------------------------

                if (extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                {
                    using var libro =
                        new XLWorkbook(archivo.OpenReadStream());

                    var hoja = libro.Worksheets.FirstOrDefault();

                    if (hoja == null || hoja.IsEmpty())
                    {
                        TempData["Error"] =
                            "El archivo Excel no contiene datos.";

                        return RedirectToAction(nameof(Importar));
                    }

                    var rango = hoja.RangeUsed();

                    if (rango == null)
                    {
                        TempData["Error"] =
                            "No se encontraron datos en el Excel.";

                        return RedirectToAction(nameof(Importar));
                    }

                    int ultimaFila =
                        rango.RangeAddress.LastAddress.RowNumber;

                    int ultimaColumna =
                        rango.RangeAddress.LastAddress.ColumnNumber;

                    var encabezados = new Dictionary<string, int>(
                        StringComparer.OrdinalIgnoreCase);

                    for (int col = 1; col <= ultimaColumna; col++)
                    {
                        string titulo =
                            NormalizarEncabezado(hoja.Cell(1, col).GetString());

                        if (!string.IsNullOrWhiteSpace(titulo))
                            encabezados[titulo] = col;
                    }

                    for (int fila = 2; fila <= ultimaFila; fila++)
                    {
                        string Obtener(params string[] nombres)
                        {
                            foreach (string nombreOriginal in nombres)
                            {
                                string nombre =
                                    NormalizarEncabezado(nombreOriginal);

                                if (encabezados.TryGetValue(nombre, out int col))
                                {
                                    return hoja.Cell(fila, col)
                                        .GetFormattedString()
                                        .Trim();
                                }
                            }

                            return string.Empty;
                        }

                        filas.Add(new[]
                        {
                            Obtener("Nombre", "Nombres"),
                            Obtener("Apellido", "Apellidos"),
                            Obtener("Telefono", "Celular", "Movil"),
                            Obtener("Email", "Correo", "Correo electronico"),
                            Obtener("Empresa", "Compania"),
                            Obtener("Segmento"),
                            Obtener("AceptaComunicaciones",
                                    "Acepta comunicaciones")
                        });
                    }
                }
                else
                {
                    // -------------------------------------------------
                    // LEER CSV
                    // -------------------------------------------------

                    using var reader = new StreamReader(
                        archivo.OpenReadStream(),
                        Encoding.UTF8,
                        detectEncodingFromByteOrderMarks: true);

                    string? encabezado = await reader.ReadLineAsync();

                    if (string.IsNullOrWhiteSpace(encabezado))
                    {
                        TempData["Error"] =
                            "El CSV está vacío o no contiene encabezados.";

                        return RedirectToAction(nameof(Importar));
                    }

                    char separador =
                        encabezado.Count(c => c == ';') >
                        encabezado.Count(c => c == ',') ? ';' : ',';

                    var columnas = SepararCsv(encabezado, separador)
                        .Select((nombre, indice) => new
                        {
                            Nombre = NormalizarEncabezado(nombre),
                            Indice = indice
                        })
                        .Where(x => !string.IsNullOrWhiteSpace(x.Nombre))
                        .GroupBy(x => x.Nombre)
                        .ToDictionary(
                            g => g.Key,
                            g => g.First().Indice,
                            StringComparer.OrdinalIgnoreCase);

                    while (await reader.ReadLineAsync() is string linea)
                    {
                        if (string.IsNullOrWhiteSpace(linea))
                            continue;

                        var valores = SepararCsv(linea, separador);

                        string Obtener(params string[] nombres)
                        {
                            foreach (string nombreOriginal in nombres)
                            {
                                string nombre =
                                    NormalizarEncabezado(nombreOriginal);

                                if (columnas.TryGetValue(nombre, out int indice) &&
                                    indice < valores.Count)
                                {
                                    return valores[indice].Trim();
                                }
                            }

                            return string.Empty;
                        }

                        filas.Add(new[]
                        {
                            Obtener("Nombre", "Nombres"),
                            Obtener("Apellido", "Apellidos"),
                            Obtener("Telefono", "Celular", "Movil"),
                            Obtener("Email", "Correo", "Correo electronico"),
                            Obtener("Empresa", "Compania"),
                            Obtener("Segmento"),
                            Obtener("AceptaComunicaciones",
                                    "Acepta comunicaciones")
                        });
                    }
                }

                // -------------------------------------------------
                // VALIDAR DUPLICADOS
                // -------------------------------------------------

                var telefonosVistos = new HashSet<string>(
                    (await _context.Contactos
                        .Where(x => x.Telefono != null && x.Telefono != "")
                        .Select(x => x.Telefono!)
                        .ToListAsync())
                    .Select(NormalizarTelefono),
                    StringComparer.OrdinalIgnoreCase);

                var emailsVistos = new HashSet<string>(
                    (await _context.Contactos
                        .Where(x => x.Email != null && x.Email != "")
                        .Select(x => x.Email!)
                        .ToListAsync())
                    .Select(NormalizarEmail),
                    StringComparer.OrdinalIgnoreCase);

                // -------------------------------------------------
                // PROCESAR FILAS
                // -------------------------------------------------

                foreach (var datos in filas)
                {
                    string nombre = datos[0].Trim();
                    string apellido = datos[1].Trim();
                    string telefono = datos[2].Trim();
                    string email = datos[3].Trim();
                    string empresa = datos[4].Trim();
                    string segmento = datos[5].Trim();
                    string autorizacion = datos[6].Trim();

                    if (string.IsNullOrWhiteSpace(nombre) ||
                        nombre.Length > 100 ||
                        apellido.Length > 100 ||
                        telefono.Length > 20 ||
                        email.Length > 150 ||
                        empresa.Length > 100 ||
                        segmento.Length > 50)
                    {
                        errores++;
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(email) &&
                        !new EmailAddressAttribute().IsValid(email))
                    {
                        errores++;
                        continue;
                    }

                    string telefonoNormalizado =
                        NormalizarTelefono(telefono);

                    string emailNormalizado =
                        NormalizarEmail(email);

                    bool existeTelefono =
                        !string.IsNullOrWhiteSpace(telefonoNormalizado) &&
                        telefonosVistos.Contains(telefonoNormalizado);

                    bool existeEmail =
                        !string.IsNullOrWhiteSpace(emailNormalizado) &&
                        emailsVistos.Contains(emailNormalizado);

                    if (existeTelefono || existeEmail)
                    {
                        duplicados++;
                        continue;
                    }

                    bool acepta =
                        autorizacion.Equals("true",
                            StringComparison.OrdinalIgnoreCase) ||
                        autorizacion.Equals("si",
                            StringComparison.OrdinalIgnoreCase) ||
                        autorizacion.Equals("sí",
                            StringComparison.OrdinalIgnoreCase);

                    var contacto = new Contacto
                    {
                        Nombre = nombre,
                        Apellido = string.IsNullOrWhiteSpace(apellido)
                            ? null : apellido,
                        Telefono = string.IsNullOrWhiteSpace(telefono)
                            ? null : telefono,
                        Email = string.IsNullOrWhiteSpace(email)
                            ? null : email,
                        Empresa = string.IsNullOrWhiteSpace(empresa)
                            ? null : empresa,
                        Segmento = string.IsNullOrWhiteSpace(segmento)
                            ? null : segmento,
                        Estado = "Activo",
                        AceptaComunicaciones = acepta,
                        FechaRegistro = DateTime.Now
                    };

                    _context.Contactos.Add(contacto);
                    importados++;

                    if (!string.IsNullOrWhiteSpace(telefonoNormalizado))
                        telefonosVistos.Add(telefonoNormalizado);

                    if (!string.IsNullOrWhiteSpace(emailNormalizado))
                        emailsVistos.Add(emailNormalizado);
                }

                await _context.SaveChangesAsync();

                TempData["Importados"] = importados;
                TempData["Duplicados"] = duplicados;
                TempData["Errores"] = errores;

                TempData["Resultado"] =
                    "Proceso de importación finalizado.";
            }
            catch (Exception)
            {
                TempData["Error"] =
                    "No se pudo procesar el archivo. Revisa el formato, los encabezados y los datos.";

                return RedirectToAction(nameof(Importar));
            }

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // EJECUCIÓN DE AUTOMATIZACIONES DE WHATSAPP
        // =====================================================

        private async Task EjecutarAutomatizacionesAsync(
            Contacto contacto, string disparador)
        {
            // No enviar si el contacto no autorizó comunicaciones
            // o no tiene un teléfono registrado.
            if (!contacto.AceptaComunicaciones ||
                string.IsNullOrWhiteSpace(contacto.Telefono))
            {
                return;
            }

            var automatizaciones = await _context.Automatizaciones
                .Where(x => x.Activa &&
                            x.Disparador != null &&
                            x.Disparador.Trim().ToLower() == disparador.ToLower() &&
                            x.Accion != null &&
                            x.Accion.Trim().ToLower() == "enviar mensaje" &&
                            x.Canal != null &&
                            x.Canal.Trim().ToLower() == "whatsapp")
                .ToListAsync();

            int enviados = 0;
            int fallidos = 0;

            foreach (var automatizacion in automatizaciones)
            {
                if (string.IsNullOrWhiteSpace(automatizacion.Mensaje))
                    continue;

                // Validar que la condición corresponda al segmento.
                if (disparador == "Contacto entra en segmento")
                {
                    string condicion =
                        automatizacion.Condicion?.Trim() ?? string.Empty;

                    string[] partes = condicion.Split('=', 2);

                    if (partes.Length != 2 ||
                        !partes[0].Trim().Equals(
                            "Segmento",
                            StringComparison.OrdinalIgnoreCase) ||
                        !partes[1].Trim().Equals(
                            contacto.Segmento?.Trim(),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                // Reemplazar variables dentro del mensaje.
                string mensaje = automatizacion.Mensaje
                    .Replace("{{Nombre}}", contacto.Nombre ?? string.Empty)
                    .Replace("{{Apellido}}", contacto.Apellido ?? string.Empty)
                    .Replace("{{Telefono}}", contacto.Telefono ?? string.Empty)
                    .Replace("{{Email}}", contacto.Email ?? string.Empty)
                    .Replace("{{Empresa}}", contacto.Empresa ?? string.Empty)
                    .Replace("{{Segmento}}", contacto.Segmento ?? string.Empty);

                var resultado = await _whatsAppService.EnviarMensajeAsync(
                    contacto.Telefono, mensaje);

                if (resultado.Exitoso)
                    enviados++;
                else
                    fallidos++;
            }

            if (enviados > 0 || fallidos > 0)
            {
                string resumen =
                    $" Automatizaciones WhatsApp: {enviados} solicitud(es) aceptada(s)";

                if (fallidos > 0)
                    resumen += $", {fallidos} con error";

                resumen += ".";

                TempData["Resultado"] =
                    (TempData["Resultado"]?.ToString() ?? string.Empty) + resumen;
            }
        }

        // =====================================================
        // FUNCIONES AUXILIARES PARA IMPORTACIÓN
        // =====================================================

        private static string NormalizarEncabezado(string valor)
        {
            if (string.IsNullOrWhiteSpace(valor))
                return string.Empty;

            string normalizado = valor.Trim()
                .TrimStart('\uFEFF')
                .ToLowerInvariant();

            normalizado = normalizado
                .Replace("á", "a")
                .Replace("é", "e")
                .Replace("í", "i")
                .Replace("ó", "o")
                .Replace("ú", "u")
                .Replace("ü", "u");

            return normalizado.Replace(" ", "")
                              .Replace("_", "")
                              .Replace("-", "");
        }

        private static string NormalizarTelefono(string? telefono)
        {
            if (string.IsNullOrWhiteSpace(telefono))
                return string.Empty;

            return new string(telefono
                .Where(c => char.IsDigit(c) || c == '+')
                .ToArray());
        }

        private static string NormalizarEmail(string? email)
        {
            return string.IsNullOrWhiteSpace(email)
                ? string.Empty
                : email.Trim().ToLowerInvariant();
        }

        private static List<string> SepararCsv(string linea, char separador)
        {
            var resultado = new List<string>();
            var campo = new StringBuilder();
            bool entreComillas = false;

            for (int i = 0; i < linea.Length; i++)
            {
                char caracter = linea[i];

                if (caracter == '"')
                {
                    if (entreComillas &&
                        i + 1 < linea.Length &&
                        linea[i + 1] == '"')
                    {
                        campo.Append('"');
                        i++;
                    }
                    else
                    {
                        entreComillas = !entreComillas;
                    }
                }
                else if (caracter == separador && !entreComillas)
                {
                    resultado.Add(campo.ToString());
                    campo.Clear();
                }
                else
                {
                    campo.Append(caracter);
                }
            }

            resultado.Add(campo.ToString());
            return resultado;
        }

        // =====================================================
        // VALIDACIÓN
        // =====================================================

        private bool ContactoExists(int id)
        {
            return _context.Contactos.Any(x => x.Id == id);
        }
    }
}