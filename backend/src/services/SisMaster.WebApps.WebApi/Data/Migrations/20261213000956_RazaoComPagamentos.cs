using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SisMaster.WebApps.WebApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class RazaoComPagamentos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PagamentoId",
                table: "LancamentosDaFicha",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LancamentosDaFicha_PagamentoId",
                table: "LancamentosDaFicha",
                column: "PagamentoId");

            // Razão completo: cada pagamento que já existe ganha as suas linhas (crédito da taxa/saldo e da anuidade) e, se foi estornado,
            // as linhas de estorno (débito), todas na geração 0. A soma do razão fica igual ao que a ficha já calculava pelos pagamentos.
            migrationBuilder.Sql(@"EXEC(N'
INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm, PagamentoId)
SELECT NEWID(), p.InscricaoId, 0, ''Credito'',
       CASE p.Tipo WHEN ''Taxa'' THEN ''PagamentoDaTaxa'' ELSE ''PagamentoDoSaldo'' END,
       p.Valor - p.ValorAnuidade, CAST(p.Data AS datetime2), p.Id
FROM PagamentosInscricao p WHERE p.Valor - p.ValorAnuidade > 0;

INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm, PagamentoId)
SELECT NEWID(), p.InscricaoId, 0, ''Credito'', ''PagamentoDaAnuidade'', p.ValorAnuidade, CAST(p.Data AS datetime2), p.Id
FROM PagamentosInscricao p WHERE p.ValorAnuidade > 0;

INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm, PagamentoId)
SELECT NEWID(), p.InscricaoId, 0, ''Debito'',
       CASE p.Tipo WHEN ''Taxa'' THEN ''EstornoDaTaxa'' ELSE ''EstornoDoSaldo'' END,
       p.Valor - p.ValorAnuidade, p.EstornadoEm, p.Id
FROM PagamentosInscricao p WHERE p.EstornadoEm IS NOT NULL AND p.Valor - p.ValorAnuidade > 0;

INSERT INTO LancamentosDaFicha (Id, InscricaoId, Geracao, Lado, Natureza, Valor, LancadoEm, PagamentoId)
SELECT NEWID(), p.InscricaoId, 0, ''Debito'', ''EstornoDaAnuidade'', p.ValorAnuidade, p.EstornadoEm, p.Id
FROM PagamentosInscricao p WHERE p.EstornadoEm IS NOT NULL AND p.ValorAnuidade > 0;
')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM LancamentosDaFicha WHERE PagamentoId IS NOT NULL");

            migrationBuilder.DropIndex(
                name: "IX_LancamentosDaFicha_PagamentoId",
                table: "LancamentosDaFicha");

            migrationBuilder.DropColumn(
                name: "PagamentoId",
                table: "LancamentosDaFicha");
        }
    }
}
