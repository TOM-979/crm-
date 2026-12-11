using System.Net.Http.Json;

namespace CRM7Canales.Services.TuPlus
{
    // Lee las cotizaciones nuevas desde el ERP de Tu Plus.
    public class ClienteErp
    {
        private readonly HttpClient _http;
        private readonly IConfiguration _config;

        public ClienteErp(HttpClient http, IConfiguration config)
        {
            _http = http;
            _config = config;
        }

        // La clave solo viaja por HTTPS (o HTTP dentro de la misma PC).
        public bool Configurado =>
            !string.IsNullOrWhiteSpace(_config["TuPlus:ApiKey"]) &&
            Uri.TryCreate(_config["TuPlus:ApiUrl"], UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps ||
             (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));

        public async Task<IReadOnlyList<CotizacionErp>> ObtenerAsync(int despuesDe, CancellationToken ct)
        {
            if (!Configurado)
                throw new InvalidOperationException("Falta configurar TuPlus:ApiUrl y TuPlus:ApiKey.");

            string url = _config["TuPlus:ApiUrl"]!.TrimEnd('/') +
                         $"/api/integracion/cotizaciones?despuesDe={despuesDe}";

            using var peticion = new HttpRequestMessage(HttpMethod.Get, url);
            peticion.Headers.Add("X-Api-Key", _config["TuPlus:ApiKey"]);

            using var respuesta = await _http.SendAsync(peticion, ct);
            respuesta.EnsureSuccessStatusCode();

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<Respuesta>(ct);

            return cuerpo?.Cotizaciones
                ?? throw new InvalidOperationException("El ERP devolvió una respuesta sin cotizaciones.");
        }

        private sealed record Respuesta(List<CotizacionErp>? Cotizaciones);
    }
}
