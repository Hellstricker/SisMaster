using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class SimuladorEProducaoPorProvedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ContasDePagamento_AssociacaoId_Provedor",
                table: "ContasDePagamento");

            migrationBuilder.AddColumn<bool>(
                name: "Producao",
                table: "CobrancasOnline",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PagamentoOnlineProducao",
                table: "Associacoes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Até aqui cada associação tinha uma conta por provedor, com o ambiente dentro dela. A conta de hoje vira o conjunto desse ambiente,
            // a associação passa a guardar o ambiente em uso e cada cobrança o ambiente em que nasceu.
            migrationBuilder.Sql(@"UPDATE a SET a.PagamentoOnlineProducao = c.Producao
                FROM Associacoes a JOIN ContasDePagamento c ON c.AssociacaoId = a.Id AND c.Provedor = a.PagamentoOnlineProvedor");
            migrationBuilder.Sql(@"UPDATE o SET o.Producao = c.Producao
                FROM CobrancasOnline o JOIN ContasDePagamento c ON c.AssociacaoId = o.AssociacaoId AND c.Provedor = o.Provedor");

            migrationBuilder.CreateIndex(
                name: "IX_ContasDePagamento_AssociacaoId_Provedor_Producao",
                table: "ContasDePagamento",
                columns: new[] { "AssociacaoId", "Provedor", "Producao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ContasDePagamento_AssociacaoId_Provedor_Producao",
                table: "ContasDePagamento");

            migrationBuilder.DropColumn(
                name: "Producao",
                table: "CobrancasOnline");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineProducao",
                table: "Associacoes");

            migrationBuilder.CreateIndex(
                name: "IX_ContasDePagamento_AssociacaoId_Provedor",
                table: "ContasDePagamento",
                columns: new[] { "AssociacaoId", "Provedor" },
                unique: true);
        }
    }
}
