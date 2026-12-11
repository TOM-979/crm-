using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM7Canales.Migrations
{
    /// <inheritdoc />
    public partial class AgregarPlantillaACampana : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlantillaMensajeId",
                table: "Campanas",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Campanas_PlantillaMensajeId",
                table: "Campanas",
                column: "PlantillaMensajeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Campanas_PlantillasMensajes_PlantillaMensajeId",
                table: "Campanas",
                column: "PlantillaMensajeId",
                principalTable: "PlantillasMensajes",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Campanas_PlantillasMensajes_PlantillaMensajeId",
                table: "Campanas");

            migrationBuilder.DropIndex(
                name: "IX_Campanas_PlantillaMensajeId",
                table: "Campanas");

            migrationBuilder.DropColumn(
                name: "PlantillaMensajeId",
                table: "Campanas");
        }
    }
}
