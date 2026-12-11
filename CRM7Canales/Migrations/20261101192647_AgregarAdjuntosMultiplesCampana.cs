using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM7Canales.Migrations
{
    /// <inheritdoc />
    public partial class AgregarAdjuntosMultiplesCampana : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CampanaAdjuntos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CampanaId = table.Column<int>(type: "int", nullable: false),
                    ArchivoNombre = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ArchivoRuta = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ArchivoTipo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    TamanoBytes = table.Column<long>(type: "bigint", nullable: false),
                    FechaSubida = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampanaAdjuntos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampanaAdjuntos_Campanas_CampanaId",
                        column: x => x.CampanaId,
                        principalTable: "Campanas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampanaAdjuntos_CampanaId",
                table: "CampanaAdjuntos",
                column: "CampanaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampanaAdjuntos");
        }
    }
}
