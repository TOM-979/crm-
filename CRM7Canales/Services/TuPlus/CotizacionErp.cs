namespace CRM7Canales.Services.TuPlus
{
    // Cotización tal como la entrega la consulta de integración del ERP.
    public record CotizacionErp(
        int Id, string Nombre, string Email, string Telefono,
        string Proyecto, decimal Total, string Notas, DateTime CreadoEn);

    public record ResultadoImportacion(int Nuevas, int? PrimerIdFallido);
}
