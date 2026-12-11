using System.Security.Cryptography;
using System.Text;
using CRM7Canales.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CRM7Canales.Tests;

public sealed class WebhookFirmaTests
{
    private const string Secreto = "secreto-de-prueba";
    private const string Cuerpo = """{"object":"whatsapp_business_account","entry":[{"texto":"Hola señora, 999888777"}]}""";

    private sealed class Registro : ILogger<WebhookController>
    {
        public readonly List<string> Lineas = new();
        public IDisposable? BeginScope<T>(T state) where T : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<T>(LogLevel l, EventId e, T state, Exception? ex, Func<T, Exception?, string> formato) =>
            Lineas.Add(formato(state, ex));
    }

    private readonly Registro _log = new();

    private static string Firmar(string cuerpo, string secreto = Secreto) =>
        "sha256=" + Convert.ToHexString(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secreto), Encoding.UTF8.GetBytes(cuerpo))).ToLowerInvariant();

    private async Task<int> Enviar(string cuerpo, string? firma, string? secreto = Secreto)
    {
        var http = new DefaultHttpContext();
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(cuerpo));
        if (firma != null) http.Request.Headers["X-Hub-Signature-256"] = firma;

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["WhatsApp:AppSecret"] = secreto }).Build();
        var controlador = new WebhookController(config, _log)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };

        return Assert.IsAssignableFrom<StatusCodeResult>(await controlador.Recibir()).StatusCode;
    }

    [Fact]
    public async Task FirmaCorrecta_SeAcepta() => Assert.Equal(200, await Enviar(Cuerpo, Firmar(Cuerpo)));

    [Fact]
    public async Task FirmaEnMayusculas_SeAcepta() =>
        Assert.Equal(200, await Enviar(Cuerpo, "sha256=" + Firmar(Cuerpo)[7..].ToUpperInvariant()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256=")]
    [InlineData("sha256=no-es-hexadecimal")]
    [InlineData("sha256=abcd")]
    [InlineData("sha1=0000000000000000000000000000000000000000")]
    public async Task FirmaAusenteOMalFormada_SeRechaza(string? firma) =>
        Assert.Equal(401, await Enviar(Cuerpo, firma));

    [Fact]
    public async Task FirmaDeOtroSecreto_SeRechaza() =>
        Assert.Equal(401, await Enviar(Cuerpo, Firmar(Cuerpo, "otro")));

    [Fact]
    public async Task CuerpoAlterado_SeRechaza() =>
        Assert.Equal(401, await Enviar(Cuerpo + " ", Firmar(Cuerpo)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task SinSecretoConfigurado_SeRechaza(string? secreto) =>
        Assert.Equal(401, await Enviar(Cuerpo, Firmar(Cuerpo, ""), secreto));

    [Fact]
    public async Task JsonInvalidoConFirmaCorrecta_Responde400() =>
        Assert.Equal(400, await Enviar("no es json", Firmar("no es json")));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ElContenidoRecibido_NoSeRegistra(bool firmaValida)
    {
        await Enviar(Cuerpo, firmaValida ? Firmar(Cuerpo) : "sha256=00");

        Assert.DoesNotContain(_log.Lineas, l => l.Contains("999888777"));
        Assert.NotEmpty(_log.Lineas);
    }
}
