using CRM7Canales.Models;
using CRM7Canales.Models.Data;
using Microsoft.EntityFrameworkCore;

namespace CRM7Canales.Services.TuPlus
{
    // Convierte cotizaciones de la web en contactos, sin duplicar personas ni cotizaciones.
    // No autoriza comunicaciones ni dispara automatizaciones.
    public class ImportadorCotizaciones
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ImportadorCotizaciones> _log;

        public ImportadorCotizaciones(ApplicationDbContext db, ILogger<ImportadorCotizaciones> log)
        {
            _db = db;
            _log = log;
        }

        public async Task<ResultadoImportacion> ImportarAsync(
            IReadOnlyList<CotizacionErp> cotizaciones, CancellationToken ct = default)
        {
            int nuevas = 0;
            int? primerFallido = null;

            foreach (var cotizacion in cotizaciones.OrderBy(c => c.Id))
            {
                try
                {
                    if (await ImportarUnaAsync(cotizacion, ct))
                        nuevas++;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    // Solo el id y el tipo de error: sin datos personales en el registro.
                    _log.LogError("No se pudo importar la cotización {Id} ({Error}).",
                        cotizacion.Id, ex.GetBaseException().GetType().Name);
                    _db.ChangeTracker.Clear();
                    primerFallido ??= cotizacion.Id;
                }
            }

            return new ResultadoImportacion(nuevas, primerFallido);
        }

        private async Task<bool> ImportarUnaAsync(CotizacionErp c, CancellationToken ct)
        {
            // Se identifica por id y fecha: si la base del ERP se recrea, los ids se repiten.
            if (await _db.CotizacionesRecibidas.AnyAsync(x => x.ErpId == c.Id && x.Fecha == c.CreadoEn, ct))
                return false;

            string? email = SiCabe(c.Email, 150);
            string? telefono = SiCabe(c.Telefono, 20);
            string? empresa = Recortar(EmpresaDe(c.Notas), 100);

            var contacto = await BuscarContactoAsync(c.Email, c.Telefono, ct);

            if (contacto == null)
            {
                contacto = new Contacto
                {
                    Nombre = Recortar(c.Nombre, 100) ?? "Sin nombre",
                    Email = email,
                    Telefono = telefono,
                    Empresa = empresa,
                    Tipo = "Interesado",
                    Estado = "Activo",
                    AceptaComunicaciones = false,
                    FechaRegistro = DateTime.SpecifyKind(c.CreadoEn, DateTimeKind.Utc).ToLocalTime()
                };
                _db.Contactos.Add(contacto);
            }
            else
            {
                // El formulario es público: a quien recibe mensajes no se le añaden canales sin verificar.
                // Los datos escritos quedan igualmente en la cotización.
                if (!contacto.AceptaComunicaciones)
                {
                    if (string.IsNullOrWhiteSpace(contacto.Email)) contacto.Email = email ?? contacto.Email;
                    if (string.IsNullOrWhiteSpace(contacto.Telefono)) contacto.Telefono = telefono ?? contacto.Telefono;
                }

                if (string.IsNullOrWhiteSpace(contacto.Empresa)) contacto.Empresa = empresa ?? contacto.Empresa;
                if (string.IsNullOrWhiteSpace(contacto.Tipo)) contacto.Tipo = "Interesado";
            }

            _db.CotizacionesRecibidas.Add(new CotizacionRecibida
            {
                ErpId = c.Id,
                Contacto = contacto,
                Nombre = Recortar(c.Nombre, 120) ?? string.Empty,
                Email = Recortar(c.Email, 160) ?? string.Empty,
                Telefono = Recortar(c.Telefono, 30) ?? string.Empty,
                Proyecto = Recortar(c.Proyecto, 120) ?? string.Empty,
                TotalUsd = c.Total,
                Fecha = c.CreadoEn
            });

            await _db.SaveChangesAsync(ct);
            return true;
        }

        private async Task<Contacto?> BuscarContactoAsync(string? email, string? telefono, CancellationToken ct)
        {
            string correo = (email ?? string.Empty).Trim().ToLowerInvariant();

            if (correo.Length > 0)
            {
                var porCorreo = await _db.Contactos
                    .Where(x => x.Email != null && x.Email.Trim().ToLower() == correo)
                    .OrderBy(x => x.Id)
                    .FirstOrDefaultAsync(ct);

                if (porCorreo != null)
                    return porCorreo;
            }

            string digitos = Digitos(telefono);

            if (digitos.Length == 0)
                return null;

            // Los formatos guardados varían (+, espacios, guiones): se comparan en memoria.
            var telefonos = await _db.Contactos
                .Where(x => x.Telefono != null && x.Telefono != "")
                .OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Telefono })
                .ToListAsync(ct);

            var coincidencia = telefonos.FirstOrDefault(x => MismoTelefono(Digitos(x.Telefono), digitos));

            return coincidencia == null
                ? null
                : await _db.Contactos.FindAsync(new object[] { coincidencia.Id }, ct);
        }

        private static string Digitos(string? valor) =>
            new((valor ?? string.Empty).Where(char.IsAsciiDigit).ToArray());

        // Iguales, o el mismo celular peruano con y sin el código 51.
        private static bool MismoTelefono(string a, string b) =>
            a.Length > 0 && (a == b ||
                (a.Length == 9 && b == "51" + a) ||
                (b.Length == 9 && a == "51" + b));

        // Las notas de la web llegan como "Empresa: X | País: Y | mensaje".
        private static string? EmpresaDe(string? notas)
        {
            const string prefijo = "Empresa: ";

            if (notas == null || !notas.StartsWith(prefijo, StringComparison.Ordinal))
                return null;

            return notas[prefijo.Length..].Split(" | ", 2)[0];
        }

        private static string? Recortar(string? valor, int maximo)
        {
            valor = valor?.Trim();

            if (string.IsNullOrEmpty(valor))
                return null;

            return valor.Length > maximo ? valor[..maximo] : valor;
        }

        // Un teléfono o correo recortado no sirve: si no cabe, se deja vacío.
        private static string? SiCabe(string? valor, int maximo)
        {
            valor = valor?.Trim();
            return string.IsNullOrEmpty(valor) || valor.Length > maximo ? null : valor;
        }
    }
}
