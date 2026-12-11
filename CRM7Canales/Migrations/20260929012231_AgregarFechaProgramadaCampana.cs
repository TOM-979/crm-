using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM7Canales.Migrations
{
    /// <inheritdoc />
    public partial class AgregarFechaProgramadaCampana : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FechaProgramada",
                table: "Campanas",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FechaProgramada",
                table: "Campanas");
        }
    }
}
