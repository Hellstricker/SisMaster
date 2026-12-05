using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class RegrasDoTorneioDeVerao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DuracaoDaProrrogacaoMinutos",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "DuracaoDoQuartoMinutos",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "MaximoAtletasPorEquipe",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "MinimoAtletasPorEquipe",
                table: "Temporadas",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "ComposicaoPorIdade",
                table: "TemporadaCategorias",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DuracaoDaProrrogacaoSegundos",
                table: "Sumulas",
                type: "int",
                nullable: false,
                defaultValue: 300);

            migrationBuilder.AddColumn<int>(
                name: "DuracaoDoQuartoSegundos",
                table: "Sumulas",
                type: "int",
                nullable: false,
                defaultValue: 600);

            migrationBuilder.AddColumn<bool>(
                name: "Coringa",
                table: "SumulaJogadores",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaximoAtletas",
                table: "InscricoesDeEquipe",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "MinimoAtletas",
                table: "InscricoesDeEquipe",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "BonusDoCoringa",
                table: "EventosSumula",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DuracaoDaProrrogacaoMinutos",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "DuracaoDoQuartoMinutos",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "MaximoAtletasPorEquipe",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "MinimoAtletasPorEquipe",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "ComposicaoPorIdade",
                table: "TemporadaCategorias");

            migrationBuilder.DropColumn(
                name: "DuracaoDaProrrogacaoSegundos",
                table: "Sumulas");

            migrationBuilder.DropColumn(
                name: "DuracaoDoQuartoSegundos",
                table: "Sumulas");

            migrationBuilder.DropColumn(
                name: "Coringa",
                table: "SumulaJogadores");

            migrationBuilder.DropColumn(
                name: "MaximoAtletas",
                table: "InscricoesDeEquipe");

            migrationBuilder.DropColumn(
                name: "MinimoAtletas",
                table: "InscricoesDeEquipe");

            migrationBuilder.DropColumn(
                name: "BonusDoCoringa",
                table: "EventosSumula");
        }
    }
}
