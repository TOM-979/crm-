using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM7Canales.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRemitenteCotizacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "CotizacionesRecibidas",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Nombre",
                table: "CotizacionesRecibidas",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Telefono",
                table: "CotizacionesRecibidas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Email",
                table: "CotizacionesRecibidas");

            migrationBuilder.DropColumn(
                name: "Nombre",
                table: "CotizacionesRecibidas");

            migrationBuilder.DropColumn(
                name: "Telefono",
                table: "CotizacionesRecibidas");
        }
    }
}
