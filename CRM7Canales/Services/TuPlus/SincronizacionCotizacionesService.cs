namespace CRM7Canales.Services.TuPlus
{
    // Cada minuto recoge las cotizaciones nuevas del ERP.
    public class SincronizacionCotizacionesService : BackgroundService
    {
        private const int PorPagina = 100;

        // Se vuelven a pedir los últimos ids por si alguno se guardó fuera de orden.
        private const int Relectura = 50;

        private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(60);

        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<SincronizacionCotizacionesService> _log;

        public SincronizacionCotizacionesService(
            IServiceScopeFactory scopes,
            ILogger<SincronizacionCotizacionesService> log)
        {
            _scopes = scopes;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Yield();

            // En memoria: cada arranque relee todo y la importación omite lo ya recibido.
            int cursor = 0;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var cliente = scope.ServiceProvider.GetRequiredService<ClienteErp>();

                    if (!cliente.Configurado)
                    {
                        _log.LogInformation(
                            "Cotizaciones web desactivadas: configura TuPlus:ApiUrl y TuPlus:ApiKey.");
                        return;
                    }

                    var importador = scope.ServiceProvider.GetRequiredService<ImportadorCotizaciones>();

                    cursor = await SincronizarAsync(
                        cliente.ObtenerAsync, importador.ImportarAsync, cursor, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _log.LogWarning(
                        "No se pudieron recoger las cotizaciones del ERP; se reintentará. {Error}: {Detalle}",
                        ex.GetType().Name, ex.Message);
                }

                try
                {
                    await Task.Delay(Intervalo, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        // Recorre las páginas pendientes y devuelve el nuevo cursor.
        public static async Task<int> SincronizarAsync(
            Func<int, CancellationToken, Task<IReadOnlyList<CotizacionErp>>> obtener,
            Func<IReadOnlyList<CotizacionErp>, CancellationToken, Task<ResultadoImportacion>> importar,
            int cursor,
            CancellationToken ct)
        {
            int desde = cursor;
            int? mayor = null;
            int? primerFallido = null;
            IReadOnlyList<CotizacionErp> pagina;

            do
            {
                pagina = await obtener(desde, ct);

                if (pagina.Count == 0)
                    break;

                var resultado = await importar(pagina, ct);
                primerFallido ??= resultado.PrimerIdFallido;
                desde = pagina.Max(c => c.Id);
                mayor = desde;
            }
            while (pagina.Count == PorPagina);

            if (primerFallido != null)
                return Math.Max(0, primerFallido.Value - 1);

            // La relectura siempre devuelve algo; si no llega nada, los ids del ERP retrocedieron
            // (base recreada o cotizaciones borradas) y se vuelve a empezar.
            return mayor == null ? 0 : Math.Max(0, mayor.Value - Relectura);
        }
    }
}
