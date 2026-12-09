using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AvisoDeAtraso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AvisoDeAtrasoDias",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<bool>(
                name: "AvisoDeAtrasoNosJogos",
                table: "Temporadas",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvisoDeAtrasoDias",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "AvisoDeAtrasoNosJogos",
                table: "Temporadas");
        }
    }
}
