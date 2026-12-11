using CRM7Canales.Controllers;
using CRM7Canales.Models;
using CRM7Canales.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CRM7Canales.Tests;

public sealed class ContactosTipoTests : BaseDePrueba
{
    private sealed class SinTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    private ContactosController Controlador()
    {
        var http = new DefaultHttpContext();
        var whatsApp = new WhatsAppService(new HttpClient(), new ConfigurationBuilder().Build(),
            NullLogger<WhatsAppService>.Instance);
        return new ContactosController(Db, whatsApp)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new SinTempData())
        };
    }

    private Contacto Guardar(string nombre, string? tipo)
    {
        var c = new Contacto { Nombre = nombre, Tipo = tipo };
        Db.Contactos.Add(c);
        Db.SaveChanges();
        Db.ChangeTracker.Clear();
        return c;
    }

    [Fact]
    public async Task Editar_ConservaTipo()
    {
        var c = Guardar("Ana", "Cliente");

        // El formulario de edición no envía el tipo.
        await Controlador().Edit(c.Id, new Contacto { Id = c.Id, Nombre = "Ana María", Estado = "Activo" });

        var guardado = Db.Contactos.AsNoTracking().Single();
        Assert.Equal("Ana María", guardado.Nombre);
        Assert.Equal("Cliente", guardado.Tipo);
    }

    [Fact]
    public async Task MarcarCliente_CambiaTipo()
    {
        var c = Guardar("Ana", "Interesado");

        var r = await Controlador().MarcarCliente(c.Id);

        Assert.IsType<RedirectToActionResult>(r);
        Assert.Equal("Cliente", Db.Contactos.AsNoTracking().Single().Tipo);
    }

    [Fact]
    public async Task MarcarCliente_IdInexistente_NoEncontrado() =>
        Assert.IsType<NotFoundResult>(await Controlador().MarcarCliente(99));

    [Fact]
    public async Task Index_FiltraPorTipo()
    {
        Guardar("Ana", "Interesado");
        Guardar("Luis", "Cliente");
        Guardar("Eva", null);

        var vista = Assert.IsType<ViewResult>(
            await Controlador().Index(null, null, null, null, tipo: "Interesado"));

        var lista = Assert.IsAssignableFrom<IEnumerable<Contacto>>(vista.Model);
        Assert.Equal("Ana", Assert.Single(lista).Nombre);
    }

    [Fact]
    public async Task Details_IncluyeCotizacionesRecientesPrimero()
    {
        var ana = Guardar("Ana", "Interesado");
        var otro = Guardar("Luis", null);
        Db.CotizacionesRecibidas.AddRange(
            new CotizacionRecibida { ErpId = 1, ContactoId = ana.Id, Proyecto = "Antigua", Fecha = new DateTime(2026, 11, 1) },
            new CotizacionRecibida { ErpId = 2, ContactoId = ana.Id, Proyecto = "Nueva", Fecha = new DateTime(2026, 11, 9) },
            new CotizacionRecibida { ErpId = 3, ContactoId = otro.Id, Proyecto = "Ajena", Fecha = new DateTime(2026, 11, 5) });
        Db.SaveChanges();

        var controlador = Controlador();
        await controlador.Details(ana.Id);

        var lista = Assert.IsType<List<CotizacionRecibida>>((object)controlador.ViewBag.Cotizaciones);
        Assert.Equal(new[] { "Nueva", "Antigua" }, lista.Select(x => x.Proyecto));
    }
}
