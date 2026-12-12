using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class RazaoDaFicha : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LancamentosDaFicha",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InscricaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Geracao = table.Column<int>(type: "int", nullable: false),
                    Lado = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Natureza = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    LancadoEm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LancamentosDaFicha", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LancamentosDaFicha_Inscricoes_InscricaoId",
                        column: x => x.InscricaoId,
                        principalTable: "Inscricoes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LancamentosDaFicha_InscricaoId_Geracao",
                table: "LancamentosDaFicha",
                columns: new[] { "InscricaoId", "Geracao" });

            // Razão: cada ficha com cobrança gerada vira a geração 1 (débito das categorias e créditos de desconto), com os mesmos valores das colunas antigas.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm)
SELECT NEWID(), Id, 1, ''Debito'', ''Categorias'', ISNULL(ValorTotal, 0), CobrancaGeradaEm FROM Inscricoes WHERE CobrancaGeradaEm IS NOT NULL;
INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm)
SELECT NEWID(), Id, 1, ''Credito'', ''DescontoPorIndicacao'', ValorDescontoIndicacao, CobrancaGeradaEm FROM Inscricoes WHERE CobrancaGeradaEm IS NOT NULL AND ISNULL(ValorDescontoIndicacao, 0) > 0;
INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm)
SELECT NEWID(), Id, 1, ''Credito'', ''DescontoIndividual'', ValorDescontoIndividual, CobrancaGeradaEm FROM Inscricoes WHERE CobrancaGeradaEm IS NOT NULL AND ISNULL(ValorDescontoIndividual, 0) > 0;
INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm)
SELECT NEWID(), Id, 1, ''Credito'', ''DescontoPorCombinacao'', ISNULL(ValorDesconto, 0) - ISNULL(ValorDescontoIndicacao, 0) - ISNULL(ValorDescontoIndividual, 0), CobrancaGeradaEm
FROM Inscricoes WHERE CobrancaGeradaEm IS NOT NULL AND ISNULL(ValorDesconto, 0) - ISNULL(ValorDescontoIndicacao, 0) - ISNULL(ValorDescontoIndividual, 0) > 0')");

            migrationBuilder.DropColumn(name: "CobrancaGeradaEm", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "ValorDesconto", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "ValorDescontoIndicacao", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "ValorDescontoIndividual", table: "Inscricoes");
            migrationBuilder.DropColumn(name: "ValorTotal", table: "Inscricoes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CobrancaGeradaEm",
                table: "Inscricoes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorDesconto",
                table: "Inscricoes",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorDescontoIndicacao",
                table: "Inscricoes",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorDescontoIndividual",
                table: "Inscricoes",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorTotal",
                table: "Inscricoes",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            // Volta os valores da geração mais recente de cada ficha para as colunas.
            migrationBuilder.Sql(@"EXEC(N'
;WITH ultima AS (SELECT InscricaoId, MAX(Geracao) AS Geracao FROM LancamentosDaFicha GROUP BY InscricaoId)
UPDATE i SET
  i.CobrancaGeradaEm = (SELECT MAX(l.LancadoEm) FROM LancamentosDaFicha l WHERE l.InscricaoId = i.Id),
  i.ValorTotal = (SELECT SUM(l.Valor) FROM LancamentosDaFicha l JOIN ultima u ON u.InscricaoId = l.InscricaoId AND u.Geracao = l.Geracao WHERE l.InscricaoId = i.Id AND l.Natureza = ''Categorias''),
  i.ValorDescontoIndicacao = (SELECT ISNULL(SUM(l.Valor), 0) FROM LancamentosDaFicha l JOIN ultima u ON u.InscricaoId = l.InscricaoId AND u.Geracao = l.Geracao WHERE l.InscricaoId = i.Id AND l.Natureza = ''DescontoPorIndicacao''),
  i.ValorDescontoIndividual = (SELECT ISNULL(SUM(l.Valor), 0) FROM LancamentosDaFicha l JOIN ultima u ON u.InscricaoId = l.InscricaoId AND u.Geracao = l.Geracao WHERE l.InscricaoId = i.Id AND l.Natureza = ''DescontoIndividual''),
  i.ValorDesconto = (SELECT ISNULL(SUM(l.Valor), 0) FROM LancamentosDaFicha l JOIN ultima u ON u.InscricaoId = l.InscricaoId AND u.Geracao = l.Geracao WHERE l.InscricaoId = i.Id AND l.Lado = ''Credito'')
FROM Inscricoes i WHERE EXISTS (SELECT 1 FROM LancamentosDaFicha l WHERE l.InscricaoId = i.Id)')");

            migrationBuilder.DropTable(
                name: "LancamentosDaFicha");
        }
    }
}
