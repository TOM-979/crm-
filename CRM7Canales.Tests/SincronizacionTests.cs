using System.Net;
using CRM7Canales.Services.TuPlus;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CRM7Canales.Tests;

public sealed class SincronizacionTests
{
    private static List<CotizacionErp> Pagina(int desde, int hasta) =>
        Enumerable.Range(desde, hasta - desde + 1)
            .Select(i => new CotizacionErp(i, "n", "", "", "p", 0, "", DateTime.UnixEpoch)).ToList();

    private static Task<int> Sincronizar(Func<int, IReadOnlyList<CotizacionErp>> obtener,
        Func<IReadOnlyList<CotizacionErp>, int?> fallido, int cursor) =>
        SincronizacionCotizacionesService.SincronizarAsync(
            (d, _) => Task.FromResult(obtener(d)),
            (c, _) => Task.FromResult(new ResultadoImportacion(c.Count, fallido(c))),
            cursor, CancellationToken.None);

    [Fact]
    public async Task RecorrePaginas()
    {
        var pedidos = new List<int>();
        var cursor = await Sincronizar(
            d => { pedidos.Add(d); return d == 0 ? Pagina(1, 100) : Pagina(101, 103); }, _ => null, 0);

        Assert.Equal(new[] { 0, 100 }, pedidos);
        Assert.Equal(53, cursor);
    }

    [Fact]
    public async Task ConFallo_CursorVuelveAntesDelFallido() =>
        Assert.Equal(6, await Sincronizar(_ => Pagina(1, 20), _ => 7, 0));

    [Fact]
    public async Task ConFalloEnPrimeraPagina_SeRecuerdaAunqueHayaMasPaginas() =>
        Assert.Equal(6, await Sincronizar(
            d => d == 0 ? Pagina(1, 100) : Pagina(101, 103), c => c[0].Id == 1 ? 7 : null, 0));

    // Con la relectura siempre debería volver algo: una respuesta vacía indica que los ids del ERP retrocedieron.
    [Fact]
    public async Task SinResultados_VuelveAEmpezar() =>
        Assert.Equal(0, await Sincronizar(_ => new List<CotizacionErp>(), _ => null, 250));

    [Fact]
    public async Task UltimaPaginaVacia_NoReiniciaElCursor() =>
        Assert.Equal(50, await Sincronizar(
            d => d == 0 ? Pagina(1, 100) : new List<CotizacionErp>(), _ => null, 0));

    private sealed class Respuesta(HttpStatusCode estado, string cuerpo) : HttpMessageHandler
    {
        public HttpRequestMessage? Peticion;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Peticion = r;
            return Task.FromResult(new HttpResponseMessage(estado) { Content = new StringContent(cuerpo) });
        }
    }

    private static ClienteErp Cliente(string url, string clave, HttpMessageHandler? h = null) =>
        new(new HttpClient(h ?? new Respuesta(HttpStatusCode.OK, "{}")), new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["TuPlus:ApiUrl"] = url, ["TuPlus:ApiKey"] = clave }).Build());

    [Theory]
    [InlineData("https://erp.ejemplo.com", "clave", true)]
    [InlineData("http://localhost:8080", "clave", true)]
    [InlineData("http://erp.ejemplo.com", "clave", false)]
    [InlineData("erp.ejemplo.com", "clave", false)]
    [InlineData("", "clave", false)]
    [InlineData("https://erp.ejemplo.com", "", false)]
    public void Configurado_ExigeClaveYDireccionSegura(string url, string clave, bool esperado) =>
        Assert.Equal(esperado, Cliente(url, clave).Configurado);

    [Fact]
    public async Task Obtener_EnviaClaveYLeeLaRespuesta()
    {
        var h = new Respuesta(HttpStatusCode.OK, """
            {"estado":"correcto","cotizaciones":[{"id":4,"nombre":"Ana","email":"a@x.com","telefono":"999","proyecto":"Web","total":10.5,"notas":"","creadoEn":"2026-11-20T15:30:00.123456Z"}]}
            """);

        var r = await Cliente("https://erp.ejemplo.com/", "secreta", h).ObtenerAsync(3, CancellationToken.None);

        Assert.Equal("https://erp.ejemplo.com/api/integracion/cotizaciones?despuesDe=3", h.Peticion!.RequestUri!.ToString());
        Assert.Equal("secreta", Assert.Single(h.Peticion.Headers.GetValues("X-Api-Key")));
        var c = Assert.Single(r);
        Assert.Equal(4, c.Id);
        Assert.Equal(10.5m, c.Total);
        Assert.Equal(DateTimeKind.Utc, c.CreadoEn.Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.OK, "{}")]
    public async Task Obtener_RespuestaNoValida_LanzaError(HttpStatusCode estado, string cuerpo) =>
        await Assert.ThrowsAnyAsync<Exception>(() =>
            Cliente("https://erp.ejemplo.com", "k", new Respuesta(estado, cuerpo)).ObtenerAsync(0, CancellationToken.None));
}
