using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM7Canales.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCotizacionesRecibidas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Tipo",
                table: "Contactos",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CotizacionesRecibidas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ErpId = table.Column<int>(type: "int", nullable: false),
                    ContactoId = table.Column<int>(type: "int", nullable: true),
                    Proyecto = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    TotalUsd = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CotizacionesRecibidas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CotizacionesRecibidas_Contactos_ContactoId",
                        column: x => x.ContactoId,
                        principalTable: "Contactos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesRecibidas_ContactoId",
                table: "CotizacionesRecibidas",
                column: "ContactoId");

            migrationBuilder.CreateIndex(
                name: "IX_CotizacionesRecibidas_ErpId_Fecha",
                table: "CotizacionesRecibidas",
                columns: new[] { "ErpId", "Fecha" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CotizacionesRecibidas");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Contactos");
        }
    }
}
