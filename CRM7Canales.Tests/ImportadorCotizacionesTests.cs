using CRM7Canales.Models;
using CRM7Canales.Services.TuPlus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CRM7Canales.Tests;

public sealed class ImportadorCotizacionesTests : BaseDePrueba
{
    private static readonly DateTime Fecha = new(2026, 11, 20, 15, 30, 0, DateTimeKind.Utc);

    private Task<ResultadoImportacion> Importar(params CotizacionErp[] c) =>
        new ImportadorCotizaciones(Db, NullLogger<ImportadorCotizaciones>.Instance).ImportarAsync(c);

    private static CotizacionErp Cot(int id, string nombre = "Ana Pérez", string email = "ana@correo.com",
        string telefono = "999888777", string notas = "Empresa: Acme | País: Perú (PE) | hola", DateTime? fecha = null) =>
        new(id, nombre, email, telefono, "Sitio corporativo", 498.19m, notas, fecha ?? Fecha.AddMinutes(id));

    private void Guardar(Contacto c) { Db.Contactos.Add(c); Db.SaveChanges(); }

    [Fact]
    public async Task PersonaNueva_CreaInteresadoSinAutorizacion()
    {
        var r = await Importar(Cot(1));

        Assert.Equal(1, r.Nuevas);
        Assert.Null(r.PrimerIdFallido);
        var c = Assert.Single(Db.Contactos);
        Assert.Equal("Ana Pérez", c.Nombre);
        Assert.Equal("Interesado", c.Tipo);
        Assert.False(c.AceptaComunicaciones);
        Assert.Equal("Activo", c.Estado);
        Assert.Null(c.Segmento);
        Assert.Equal("Acme", c.Empresa);
        Assert.Equal(Fecha.AddMinutes(1).ToLocalTime(), c.FechaRegistro);
        var q = Assert.Single(Db.CotizacionesRecibidas);
        Assert.Equal(c.Id, q.ContactoId);
        Assert.Equal(498.19m, q.TotalUsd);
    }

    [Theory]
    [InlineData("Empresa:  | País: Perú (PE) | hola")]
    [InlineData("nota suelta")]
    [InlineData("")]
    public async Task SinEmpresaEnNotas_QuedaVacia(string notas)
    {
        await Importar(Cot(1, notas: notas));
        Assert.Null(Assert.Single(Db.Contactos).Empresa);
    }

    [Fact]
    public async Task MismaCotizacionDosVeces_NoDuplica()
    {
        await Importar(Cot(1));
        var r = await Importar(Cot(1));

        Assert.Equal(0, r.Nuevas);
        Assert.Single(Db.Contactos);
        Assert.Single(Db.CotizacionesRecibidas);
    }

    [Fact]
    public async Task MismoCorreoOtraMayuscula_ReutilizaContacto()
    {
        await Importar(Cot(1), Cot(2, email: " ANA@Correo.com ", telefono: "911111111"));

        Assert.Single(Db.Contactos);
        Assert.Equal(2, Db.CotizacionesRecibidas.Count());
    }

    [Theory]
    [InlineData("916828870", "+51 916 828 870")]
    [InlineData("+51916828870", "916-828-870")]
    public async Task TelefonoConPrefijo_ReutilizaContacto(string guardado, string llega)
    {
        Guardar(new Contacto { Nombre = "Luis", Telefono = guardado });
        await Importar(Cot(1, email: "otro@correo.com", telefono: llega));
        Assert.Single(Db.Contactos);
    }

    [Fact]
    public async Task CamposVacios_NoCoinciden()
    {
        Guardar(new Contacto { Nombre = "Sin datos", Email = "", Telefono = "" });
        Guardar(new Contacto { Nombre = "Sin datos 2" });
        await Importar(Cot(1, email: "", telefono: ""));
        Assert.Equal(3, Db.Contactos.Count());
    }

    [Fact]
    public async Task Existente_SoloCompletaVacios_YClienteNoRetrocede()
    {
        Guardar(new Contacto
        {
            Nombre = "Anita", Email = "ana@correo.com", Estado = "Inactivo",
            AceptaComunicaciones = true, Segmento = "VIP", Tipo = "Cliente"
        });

        await Importar(Cot(1));

        var c = Assert.Single(Db.Contactos.AsNoTracking());
        Assert.Equal("Anita", c.Nombre);
        Assert.Null(c.Telefono);
        Assert.Equal("Acme", c.Empresa);
        Assert.Equal("Cliente", c.Tipo);
        Assert.Equal("Inactivo", c.Estado);
        Assert.Equal("VIP", c.Segmento);
        Assert.True(c.AceptaComunicaciones);
    }

    [Fact]
    public async Task ExistenteNoAutorizado_CompletaTelefonoVacio()
    {
        Guardar(new Contacto { Nombre = "Ana", Email = "ana@correo.com" });
        await Importar(Cot(1));
        Assert.Equal("999888777", Assert.Single(Db.Contactos.AsNoTracking()).Telefono);
    }

    [Fact]
    public async Task ExistenteSinTipo_PasaAInteresado_SinPisarDatos()
    {
        Guardar(new Contacto { Nombre = "Ana", Email = "ana@correo.com", Telefono = "900000000", Empresa = "Otra" });
        await Importar(Cot(1));

        var c = Assert.Single(Db.Contactos.AsNoTracking());
        Assert.Equal("Interesado", c.Tipo);
        Assert.Equal("900000000", c.Telefono);
        Assert.Equal("Otra", c.Empresa);
    }

    [Fact]
    public async Task ContactoBorrado_NoReaparece_PeroCotizacionNuevaSi()
    {
        await Importar(Cot(1));
        Db.Contactos.Remove(Db.Contactos.Single());
        await Db.SaveChangesAsync();
        Db.ChangeTracker.Clear();

        await Importar(Cot(1));
        Assert.Empty(Db.Contactos);
        Assert.Null(Assert.Single(Db.CotizacionesRecibidas).ContactoId);

        await Importar(Cot(2));
        Assert.Single(Db.Contactos);
    }

    [Fact]
    public async Task IdsReiniciados_ImportaPorFecha()
    {
        await Importar(Cot(1));
        var r = await Importar(Cot(1, fecha: Fecha.AddDays(40)));
        Assert.Equal(1, r.Nuevas);
        Assert.Equal(2, Db.CotizacionesRecibidas.Count());
    }

    [Fact]
    public async Task DatosLargos_SeAjustan()
    {
        await Importar(Cot(1, nombre: new string('n', 120), telefono: new string('9', 30),
            email: new string('c', 150) + "@x.com", notas: $"Empresa: {new string('e', 130)} | resto"));

        var c = Assert.Single(Db.Contactos);
        Assert.Equal(100, c.Nombre.Length);
        Assert.Equal(100, c.Empresa!.Length);
        Assert.Null(c.Telefono);
        Assert.Null(c.Email);
    }

    [Fact]
    public async Task CotizacionUnidaAOtroContacto_ConservaQuienLaEnvio()
    {
        Guardar(new Contacto { Nombre = "Ana", Email = "ana@a.com", Telefono = "916828870" });

        await Importar(Cot(1, nombre: "Luis Soto", email: "luis@b.com", telefono: "916828870"));

        var q = Assert.Single(Db.CotizacionesRecibidas.AsNoTracking());
        Assert.Equal("Luis Soto", q.Nombre);
        Assert.Equal("luis@b.com", q.Email);
        Assert.Equal("916828870", q.Telefono);
    }

    [Fact]
    public async Task DatosDelRemitenteLargos_SeRecortan()
    {
        await Importar(Cot(1, nombre: new string('n', 200), email: new string('c', 200), telefono: new string('9', 60)));

        var q = Assert.Single(Db.CotizacionesRecibidas);
        Assert.Equal(120, q.Nombre.Length);
        Assert.Equal(160, q.Email.Length);
        Assert.Equal(30, q.Telefono.Length);
    }

    [Theory]
    [InlineData("ana@correo.com", null)]
    [InlineData(null, "999888777")]
    public async Task ContactoAutorizado_NoRecibeCorreoNiTelefonoDelFormulario(string? email, string? telefono)
    {
        Guardar(new Contacto { Nombre = "Ana", Email = email, Telefono = telefono, AceptaComunicaciones = true });

        await Importar(Cot(1));

        var c = Assert.Single(Db.Contactos.AsNoTracking());
        Assert.Equal(email, c.Email);
        Assert.Equal(telefono, c.Telefono);
        Assert.Equal("Acme", c.Empresa);
    }

    [Fact]
    public async Task NombreVacio_UsaSinNombre()
    {
        await Importar(Cot(1, nombre: "  "));
        Assert.Equal("Sin nombre", Assert.Single(Db.Contactos).Nombre);
    }

    [Fact]
    public async Task FalloAlGuardarUna_NoDetieneLasDemas_YDevuelveSuId()
    {
        // Un disparador de la base hace fallar solo el guardado de esa persona.
        await Db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER falla BEFORE INSERT ON Contactos WHEN NEW.Nombre = 'Falla' BEGIN SELECT RAISE(ABORT, 'x'); END;");

        var r = await Importar(Cot(1), Cot(2, nombre: "Falla", email: "f@correo.com", telefono: "911111111"),
            Cot(3, nombre: "Eva", email: "eva@correo.com", telefono: "922222222"));

        Assert.Equal(2, r.Nuevas);
        Assert.Equal(2, r.PrimerIdFallido);
        Assert.Equal(2, Db.Contactos.Count());
        Assert.Equal(2, Db.CotizacionesRecibidas.Count());
    }
}
