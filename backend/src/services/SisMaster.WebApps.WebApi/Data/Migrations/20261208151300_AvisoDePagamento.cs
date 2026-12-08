using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class AvisoDePagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LinkDePagamento",
                table: "Inscricoes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                table: "Associacoes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FavorecidoPix",
                table: "Associacoes",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoChavePix",
                table: "Associacoes",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LinkDePagamento",
                table: "Inscricoes");

            migrationBuilder.DropColumn(
                name: "ChavePix",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "FavorecidoPix",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "TipoChavePix",
                table: "Associacoes");
        }
    }
}
