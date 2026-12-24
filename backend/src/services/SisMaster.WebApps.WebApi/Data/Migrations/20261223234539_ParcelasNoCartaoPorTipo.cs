using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ParcelasNoCartaoPorTipo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "PagamentoOnlineMaximoDeParcelas",
                table: "Associacoes",
                newName: "PagamentoOnlineParcelasTorneio");

            migrationBuilder.AddColumn<int>(
                name: "ParcelasNoCartaoCustosFinais",
                table: "Temporadas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ParcelasNoCartaoTorneio",
                table: "Temporadas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PagamentoOnlineParcelasAssociacao",
                table: "Associacoes",
                type: "int",
                nullable: false,
                defaultValue: 12);

            migrationBuilder.AddColumn<int>(
                name: "PagamentoOnlineParcelasCustosFinais",
                table: "Associacoes",
                type: "int",
                nullable: false,
                defaultValue: 12);

            // Quem já tinha um teto único mantém o mesmo valor nos três tipos (a coluna antiga virou a da taxa de torneio).
            migrationBuilder.Sql(
                "UPDATE Associacoes SET PagamentoOnlineParcelasAssociacao = PagamentoOnlineParcelasTorneio, PagamentoOnlineParcelasCustosFinais = PagamentoOnlineParcelasTorneio");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ParcelasNoCartaoCustosFinais",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "ParcelasNoCartaoTorneio",
                table: "Temporadas");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineParcelasAssociacao",
                table: "Associacoes");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineParcelasCustosFinais",
                table: "Associacoes");

            migrationBuilder.RenameColumn(
                name: "PagamentoOnlineParcelasTorneio",
                table: "Associacoes",
                newName: "PagamentoOnlineMaximoDeParcelas");
        }
    }
}
