using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProvedorDePagamentoPorAssociacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssociacaoId",
                table: "CobrancasOnline",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // As cobranças que já existem passam a saber de qual associação são (pela ficha do primeiro item).
            migrationBuilder.Sql(@"UPDATE c SET c.AssociacaoId = x.AssociacaoId
FROM CobrancasOnline c
CROSS APPLY (SELECT TOP 1 i.AssociacaoId FROM ItensDeCobrancaOnline it JOIN Inscricoes i ON i.Id = it.InscricaoId WHERE it.CobrancaOnlineId = c.Id) x");

            migrationBuilder.AddColumn<string>(
                name: "PagamentoOnlineProvedor",
                table: "Associacoes",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContasDePagamento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssociacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Provedor = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CredenciaisProtegidas = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Producao = table.Column<bool>(type: "bit", nullable: false),
                    AtualizadaEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UltimoTesteEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UltimoTesteOk = table.Column<bool>(type: "bit", nullable: true),
                    UltimoTesteErro = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContasDePagamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContasDePagamento_Associacoes_AssociacaoId",
                        column: x => x.AssociacaoId,
                        principalTable: "Associacoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CobrancasOnline_AssociacaoId_Provedor_Status",
                table: "CobrancasOnline",
                columns: new[] { "AssociacaoId", "Provedor", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ContasDePagamento_AssociacaoId_Provedor",
                table: "ContasDePagamento",
                columns: new[] { "AssociacaoId", "Provedor" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ContasDePagamento");

            migrationBuilder.DropIndex(
                name: "IX_CobrancasOnline_AssociacaoId_Provedor_Status",
                table: "CobrancasOnline");

            migrationBuilder.DropColumn(
                name: "AssociacaoId",
                table: "CobrancasOnline");

            migrationBuilder.DropColumn(
                name: "PagamentoOnlineProvedor",
                table: "Associacoes");
        }
    }
}
